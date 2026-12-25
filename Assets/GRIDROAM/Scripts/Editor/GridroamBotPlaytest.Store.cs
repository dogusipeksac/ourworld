#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode store: buys every product from Unity's test store, then photographs the store window on phone and tablet shapes (Logs/Store).</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_store()
        {
            yield return FishBoot();
            _context = "store";
            Directory.CreateDirectory("Logs/Store");
            SaveData d = SaveManager.Instance.Data;
            d.money = 600000; yield return 8f; // let the net worth goals pay their rewards first
            PremiumStorePanel.OpenStore();
            yield return 1.5f;
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            Expect(iap.IsProductsLoaded, "test store sent its products");

            Button Offer(string id) => PremiumStorePanel.Instance.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "BtnBuy" && b.transform.parent.name == "Offer_" + id.Split('.').Last());
            foreach (OurWorldIapProductSpec p in OurWorldIapCatalog.MoneyPacks.Concat(OurWorldIapCatalog.DeveloperSupportTiers))
                for (int round = 1; round <= 2; round++)
                {
                    int money = d.money, orders = d.processedIapOrderIds.Count;
                    Button b = Offer(p.ProductId);
                    if (b == null || !b.interactable) { Bug("no live button for " + p.ProductId); continue; }
                    if (round == 1)
                    {
                        b.onClick.Invoke(); yield return .2f;
                        Expect(iap.IsBusy, "buttons wait while the store window is open");
                        AnswerTestStore(false); yield return .3f;
                        Expect(d.money == money && d.processedIapOrderIds.Count == orders && !iap.IsBusy, $"{p.ProductId} cancelled: nothing given, \"{iap.LastStatusMessage}\"");
                    }
                    b.onClick.Invoke(); yield return .2f;
                    AnswerTestStore(true); yield return .4f;
                    Expect(d.money == money + p.GameMoney && d.processedIapOrderIds.Count == orders + 1 && !iap.IsBusy, $"{p.ProductId} #{round}: money {money} -> {d.money}, orders {orders} -> {d.processedIapOrderIds.Count}, busy {iap.IsBusy}");
                }
            int open = ((IDictionary)typeof(OurWorldIapManager).GetField("_openOrders", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(iap)).Count;
            Expect(open == 0, $"every order confirmed with the store, {open} open");
            int before = d.money;
            iap.RestorePurchases(); yield return .5f;
            Expect(d.money == before, $"restore gives no money again: {before} -> {d.money}");
            iap.Buy(OurWorldIapCatalog.LuxuryGarageBoatId); yield return .4f;
            Expect(!d.ownsIapLuxuryGarageBoat, "an old pack cannot be bought");
            PremiumStorePanel.Instance.Close();
            Object.Destroy(PremiumStorePanel.Instance.gameObject);
            yield return .3f;

            foreach ((string shape, int w, int h) in new[] { ("phone", 2340, 1080), ("small", 1334, 750), ("tablet", 2048, 1536) })
            {
                foreach (string lang in new[] { "tr", "en" })
                {
                    LocalizationService.Instance.LoadLanguage(lang);
                    PremiumStorePanel.OpenStore(); yield return .7f;
                    StorePanelShot(shape + "_" + lang, w, h);
                    PremiumStorePanel.Instance.Close();
                    d.ownsIapTacticalWeaponSkins = d.ownsIapLuxuryGarageBoat = d.ownsIapVipPetAccessories = true;
                    PremiumStorePanel.OpenStore(); yield return .4f;
                    StorePanelShot(shape + "_" + lang + "_owner", w, h);
                    PremiumStorePanel.Instance.Close();
                    d.ownsIapTacticalWeaponSkins = d.ownsIapLuxuryGarageBoat = d.ownsIapVipPetAccessories = false;
                }
                LocalizationService.Instance.LoadLanguage("tr");
                PremiumStorePanel.OpenStore(); yield return .4f;
                Type t = typeof(OurWorldIapManager);
                var products = (IDictionary)t.GetField("_productsById", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(iap);
                var kept = new System.Collections.Generic.List<DictionaryEntry>();
                foreach (DictionaryEntry e in products) kept.Add(e);
                products.Clear();
                t.GetProperty("IsProductsLoaded").SetValue(iap, false);
                InvokePrivate(iap, "StoreLost"); yield return .3f;
                StorePanelShot(shape + "_tr_offline", w, h);
                Button retry = PremiumStorePanel.Instance.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "BtnRetryStore");
                if (retry == null) { Bug("no retry button while offline"); foreach (DictionaryEntry e in kept) products[e.Key] = e.Value; }
                else { retry.onClick.Invoke(); yield return 1f; Expect(iap.IsProductsLoaded, "try again brings the prices back"); }
                PremiumStorePanel.Instance.Close(); yield return .3f;
            }
            Note("store finished");
        }

        /// <summary>Presses Buy or Cancel in the window Unity's test store puts up.</summary>
        private static void AnswerTestStore(bool buy)
        {
            MonoBehaviour window = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name == "UIFakeStoreWindow");
            if (window == null) { Bug("test store window did not open"); return; }
            ((Action)window.GetType().GetField(buy ? "m_OnOk" : "m_OnCancel", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window))();
            Object.Destroy(window.gameObject);
        }

        /// <summary>Picture plus a check that every text of the window fits its box.</summary>
        private static void StorePanelShot(string name, int w, int h)
        {
            // Batch mode keeps its own screen size, so give the window the scale ResponsiveTabletLayout uses for this shape.
            bool tablet = w <= h * 1.66f;
            var scaler = PremiumStorePanel.Instance.GetComponentInChildren<CanvasScaler>();
            scaler.referenceResolution = tablet ? new Vector2(1600f, 1600f * h / w) : new Vector2(1920f, 1080f) * .76f;
            scaler.matchWidthOrHeight = tablet ? 0f : .88f;
            float unit = Mathf.Pow(w / scaler.referenceResolution.x, 1f - scaler.matchWidthOrHeight) * Mathf.Pow(h / scaler.referenceResolution.y, scaler.matchWidthOrHeight);
            var card = (RectTransform)scaler.GetComponentsInChildren<Transform>().First(t => t.name == "PremiumStoreCard");
            float safeW = tablet ? 1f : .92f, safeH = tablet ? 1f : .96f;
            card.localScale = Vector3.one * Mathf.Clamp(Mathf.Min((w / unit * safeW - 44f) / card.sizeDelta.x, (h / unit * safeH - 40f) / card.sizeDelta.y), .56f, tablet ? 1.35f : 1f);
            Canvas.ForceUpdateCanvases();
            foreach (Text t in PremiumStorePanel.Instance.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                TextGenerator g = t.cachedTextGenerator;
                if (g.characterCountVisible < t.text.Length) Bug($"{name}: text cut, {g.characterCountVisible}/{t.text.Length}: {t.text}");
            }
            FishShot("Store/" + name, null, null, w, h);
        }
    }
}
#endif
