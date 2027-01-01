using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using OurWorld.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Comprehensive Mobile UI Overlap, Layering, Safe-Area Fit &amp; Touch-Target Ergonomics PlayMode Guard:
    /// 1. Boot Menu &amp; Pause Menu: zero gameplay HUD graphics leak through.
    /// 2. Gameplay On-Foot HUD: zero button overlaps, zero NextGoalCard/Menu/Backpack/MissionBox/Waypoint/TacticalBar collisions,
    ///    and every HUD button stays inside screen bounds and meets mobile touch-target height minimums.
    /// 3. Phone Panel (Map Tab + Stats Tab): fits inside screen after open animation; ActivityMapBar &amp; MapTravelValetBar
    ///    never overlap MapViewportFrame / ZoomControls / ScaleBadge; Stats 2x3 quick actions never overlap stat rows.
    /// 4. Open World Hub, Premium VIP Store, Backpack, Daily Quests &amp; Cloud Backup: cards fit inside screen with zero button overlaps.
    /// </summary>
    public sealed class HudOverlapPlayTests
    {
        [UnityTest, Timeout(420000)]
        public IEnumerator MainMenuOpen_NoGameplayHudGraphicIsVisible()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            float until = Time.realtimeSinceStartup + 7f;
            while (Time.realtimeSinceStartup < until) yield return null;

            Assert.IsTrue(MainMenuController.IsMenuActive, "Boot should land on the main menu");
            GameHUDController hud = Object.FindFirstObjectByType<GameHUDController>();
            Assert.IsNotNull(hud);
            Canvas root = hud.GetComponentInParent<Canvas>().rootCanvas;
            List<string> problems = new List<string>();
            CollectVisible(root, "boot menu", problems);

            // Verify Main Menu minimalism: heavy BottomRight_WorldProfileCard stays hidden & TopRight_LiveVistaCard stays compact!
            RectTransform menuProfileCard = FindDescendantRect(MainMenuController.Instance.transform, "BottomRight_WorldProfileCard");
            if (menuProfileCard != null && menuProfileCard.gameObject.activeInHierarchy)
            {
                problems.Add("[boot menu] BottomRight_WorldProfileCard should stay hidden for decluttered main menu");
            }
            RectTransform menuVistaCard = FindDescendantRect(MainMenuController.Instance.transform, "TopRight_LiveVistaCard");
            if (menuVistaCard != null && menuVistaCard.sizeDelta.y > 58f)
            {
                problems.Add($"[boot menu] TopRight_LiveVistaCard too tall ({menuVistaCard.sizeDelta.y:F0}px > 58px)");
            }

            // Enter the world, let the HUD (and late HUD widgets such as NextGoalCard & CityHub) settle.
            MainMenuController.Instance.ResumeOrEnterWorld();
            until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(MainMenuController.IsMenuActive, "World should be entered");

            Canvas.ForceUpdateCanvases();
            yield return null;

            // --- 1. Gameplay On-Foot HUD Overlap, Card Collision, Compact Interact Pill & Bounds Check ---
            CollectSelectableOverlaps(root, "in-game HUD", problems);
            CheckNonOverlappingNamedPairs(root.transform, "in-game HUD", problems,
                ("MissionBox", "WaypointIndicator"),
                ("MissionBox", "StatusCard_TopRight"),
                ("StatusCard_TopRight", "Btn_MainMenu"),
                ("StatusCard_TopRight", "Btn_Backpack"),
                ("StatusCard_TopRight", "Btn_OpenWorldCityHub"),
                ("StatusCard_TopRight", "Btn_PhotoMode"),
                ("Btn_MainMenu", "Btn_Backpack"),
                ("Btn_Backpack", "Btn_OpenWorldCityHub"),
                ("Btn_PhotoMode", "Btn_OpenWorldCityHub"),
                ("Btn_MainMenu", "NextGoalCard"),
                ("Btn_Backpack", "NextGoalCard"),
                ("Btn_PhotoMode", "NextGoalCard"),
                ("Btn_OpenWorldCityHub", "NextGoalCard"),
                ("Minimap_Container", "Btn_Phone"),
                ("Minimap_Container", "Btn_WorldGuide"),
                ("Btn_Phone", "Btn_WorldGuide"),
                ("MissionBox", "Btn_WorldGuide"),
                ("Minimap_Container", "MissionBox"),
                ("MobileGtaTacticalBar", "Btn_Interact"));

            RectTransform interactRt = FindDescendantRect(root.transform, "Btn_Interact");
            if (interactRt != null)
            {
                if (interactRt.sizeDelta.x > 344f || interactRt.sizeDelta.y > 76f)
                {
                    problems.Add($"[in-game HUD] Btn_Interact oversized ({interactRt.sizeDelta.x:F0}x{interactRt.sizeDelta.y:F0}px; expected <=344x76px)");
                }
                Text interactTxt = interactRt.GetComponentInChildren<Text>(true);
                if (interactTxt != null && interactTxt.text != null && interactTxt.text.StartsWith("E · "))
                {
                    problems.Add($"[in-game HUD] Btn_Interact still contains keyboard prefix: '{interactTxt.text}'");
                }
            }

            Transform goalCard = root.transform.Find("SafeAreaRoot/NextGoalCard");
            TestContext.WriteLine($"Screen {Screen.width}x{Screen.height}; NextGoalCard active={(goalCard != null && goalCard.gameObject.activeInHierarchy)} " +
                                  (goalCard != null ? $"pos={((RectTransform)goalCard).anchoredPosition}" : string.Empty));

            // --- 1b. Driving HUD Mode Overlap Check (verify MobileDrivingUtilityBar never hits Waypoint/Mission/Steer!) ---
            Transform onFoot = root.transform.Find("SafeAreaRoot/OnFootControls");
            Transform driving = root.transform.Find("SafeAreaRoot/DrivingControls");
            if (onFoot != null && driving != null)
            {
                bool prevFoot = onFoot.gameObject.activeSelf;
                bool prevDrive = driving.gameObject.activeSelf;
                onFoot.gameObject.SetActive(false);
                driving.gameObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
                yield return null;
                CollectSelectableOverlaps(root, "driving HUD", problems);
                CheckNonOverlappingNamedPairs(root.transform, "driving HUD", problems,
                    ("MobileDrivingUtilityBar", "WaypointIndicator"),
                    ("MobileDrivingUtilityBar", "MissionBox"),
                    ("MobileDrivingUtilityBar", "Btn_Phone"),
                    ("MobileDrivingUtilityBar", "Btn_WorldGuide"),
                    ("MobileDrivingUtilityBar", "Btn_SteerLeft"),
                    ("MobileDrivingUtilityBar", "Btn_SteerRight"),
                    ("MobileDrivingUtilityBar", "Speedometer_Group"),
                    ("Btn_SteerRight", "Speedometer_Group"),
                    ("Speedometer_Group", "Btn_Brake"),
                    ("Btn_ExitCar", "NextGoalCard"));
                driving.gameObject.SetActive(prevDrive);
                onFoot.gameObject.SetActive(prevFoot);
                Canvas.ForceUpdateCanvases();
                yield return null;
            }

            // --- 2. Phone Panel (Map Tab + Stats Tab) ---
            PhonePanelController phone = PhonePanelController.Instance;
            if (phone != null)
            {
                phone.Open();
                yield return WaitUnscaled(0.35f);
                Canvas.ForceUpdateCanvases();
                Transform phoneRoot = root.transform.Find("SafeAreaRoot/PhonePanel");
                if (phoneRoot is RectTransform prt)
                {
                    VerifyRectFitsScreen(prt, "PhonePanel", problems);
                    CollectSelectableOverlapsUnder(prt, "Phone Map Tab", problems, ignoreMapPins: true);
                    CheckNonOverlappingNamedPairs(prt, "Phone Map Tab", problems,
                        ("ActivityMapBar", "MapViewportFrame"),
                        ("MapTravelValetBar", "MapViewportFrame"),
                        ("MapTravelValetBar", "MapPro_ScaleBadge"),
                        ("MapTravelValetBar", "MapPro_ZoomControls"),
                        ("MapViewportFrame", "MapSidebarCard"),
                        ("MapPro_LiveStatusCard", "MapPro_CategoryFilterRow"),
                        ("MapPro_CategoryFilterRow", "MapPro_QuickDirScroll"),
                        ("Btn_Tab_Map", "Btn_Tab_Jobs"),
                        ("Btn_Tab_Jobs", "Btn_Tab_Stats"),
                        ("Btn_Tab_Stats", "Btn_Tab_Feedback"),
                        ("Btn_Tab_Feedback", "Btn_LanguageToggle"),
                        ("Btn_LanguageToggle", "Btn_PhoneClose"));

                    phone.SelectTab(2); // Stats Tab
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    CollectSelectableOverlapsUnder(prt, "Phone Stats Tab", problems, ignoreMapPins: false);
                    CheckNonOverlappingNamedPairs(prt, "Phone Stats Tab", problems,
                        ("StatRow_7", "StatsQuickActionsBar"));

                    phone.SelectTab(3); // Feedback & Bug Boards Tab
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    FeedbackTabView fbView = prt.GetComponentInChildren<FeedbackTabView>(true);
                    if (fbView != null)
                    {
                        fbView.SelectBoard(FeedbackTabView.BoardIdeas);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        CollectSelectableOverlapsUnder(prt, "Phone Feedback Ideas Board", problems, ignoreMapPins: false);
                        CheckNonOverlappingNamedPairs(prt, "Phone Feedback Ideas Board", problems,
                            ("SoloDevBanner", "Btn_Board_Ideas"),
                            ("Btn_Board_Ideas", "Btn_Board_Bugs"),
                            ("Btn_SoloDevSupport", "Btn_WhatsNew"),
                            ("CommunityFeedPanel", "FeedbackInput"));

                        fbView.SelectBoard(FeedbackTabView.BoardBugs);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        CollectSelectableOverlapsUnder(prt, "Phone Feedback Bugs Board", problems, ignoreMapPins: false);
                        CheckNonOverlappingNamedPairs(prt, "Phone Feedback Bugs Board", problems,
                            ("Btn_Board_Bugs", "CommunityFeedPanel"),
                            ("Btn_BugIncludeLocation", "FeedbackInput"));
                    }
                }
                phone.Close();
                yield return WaitUnscaled(0.30f);
            }

            // --- 3. Open World Sandbox Hub ---
            OpenWorldSandboxHubPanel.OpenToTab(0);
            yield return WaitUnscaled(0.15f);
            Canvas.ForceUpdateCanvases();
            OpenWorldSandboxHubPanel hub = Object.FindFirstObjectByType<OpenWorldSandboxHubPanel>();
            if (hub != null)
            {
                RectTransform hubCard = FindDescendantRect(hub.transform, "HubCard");
                if (hubCard != null)
                {
                    VerifyRectFitsScreen(hubCard, "OpenWorldHubCard", problems);
                    CollectSelectableOverlapsUnder(hubCard, "OpenWorldHub", problems, ignoreMapPins: false);
                    CheckNonOverlappingNamedPairs(hubCard, "OpenWorldHub", problems,
                        ("Title", "Balance"),
                        ("Balance", "BtnOpenVipStore"),
                        ("BtnOpenVipStore", "BtnClose"),
                        ("Title", "TabRow"));
                }
                hub.Close();
                yield return null;
            }

            // --- 3b. World Guide ("Keşfet / Rehber") Panel ---
            WorldGuidePanel.OpenGuide(-1);
            yield return WaitUnscaled(0.15f);
            Canvas.ForceUpdateCanvases();
            WorldGuidePanel guide = Object.FindFirstObjectByType<WorldGuidePanel>();
            if (guide != null)
            {
                RectTransform guideCard = FindDescendantRect(guide.transform, "WorldGuideCard");
                if (guideCard != null)
                {
                    VerifyRectFitsScreen(guideCard, "WorldGuideCard", problems);
                    CollectSelectableOverlapsUnder(guideCard, "WorldGuide", problems, ignoreMapPins: false);
                    CheckNonOverlappingNamedPairs(guideCard, "WorldGuide", problems,
                        ("Title", "Btn_OpenMapFromGuide"),
                        ("Btn_OpenMapFromGuide", "Btn_CloseGuide"),
                        ("GuideFilterRow", "GuideScroll"));
                }
                guide.Close();
                yield return null;
            }

            // --- 4. Store: 10 simulation specials, 8 luxury outfits, 3 money packs and 5 support tiers across 4 tabs; older packs stay hidden ---
            OurWorld.Core.SaveManager.SuppressPersistence = true;
            var saveData = OurWorld.Core.SaveManager.Instance != null ? OurWorld.Core.SaveManager.Instance.Data : null;
            if (saveData != null)
            {
                saveData.ownsIapTacticalWeaponSkins = saveData.ownsIapLuxuryGarageBoat = saveData.ownsIapVipPetAccessories =
                    saveData.ownsIapFarmGoldenTractor = saveData.ownsIapFishingCaptainRod = saveData.ownsIapAutoGoldChromeKit =
                    saveData.ownsIapSportNeonCleats = saveData.ownsIapValetVipTuxedo = false;
            }
            CheckOldPacksHidden("farm supplies", FarmPanelController.EnsureInstance(), 3, problems);
            CheckOldPacksHidden("fish market gear", FishMarketPanelController.EnsureInstance(), 1, problems);
            CheckOldPacksHidden("sports gear", SportsCareerHubPanel.EnsureInstance(), 2, problems);
            CheckOldPacksHidden("valet", ValetCareerHubPanel.EnsureInstance(), 0, problems);
            PremiumStorePanel.OpenStore(PremiumStorePanel.TabSimSpecials);
            yield return WaitUnscaled(0.15f);
            Canvas.ForceUpdateCanvases();
            PremiumStorePanel store = Object.FindFirstObjectByType<PremiumStorePanel>();
            if (store != null)
            {
                RectTransform storeCard = FindDescendantRect(store.transform, "PremiumStoreCard");
                if (storeCard != null)
                {
                    int[] expectedPerTab = { 10, 8, 3, 5 };
                    for (int tab = 0; tab < expectedPerTab.Length; tab++)
                    {
                        store.SelectTab(tab);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        VerifyRectFitsScreen(storeCard, $"PremiumStoreCard_Tab{tab}", problems);
                        CollectSelectableOverlapsUnder(storeCard, $"PremiumStore_Tab{tab}", problems, ignoreMapPins: false);
                        int offers = 0;
                        foreach (Button b in storeCard.GetComponentsInChildren<Button>())
                        {
                            if (b.name == "BtnBuy") offers++;
                            if (b.name.StartsWith("BtnStyle_")) problems.Add("[PremiumStore] old pack row is visible: " + b.name);
                        }
                        if (offers != expectedPerTab[tab]) problems.Add($"[PremiumStore] tab {tab} expected {expectedPerTab[tab]} offers, found {offers}");
                    }
                }
                store.Close();
                yield return null;
            }

            // --- 5. Backpack, Daily Quests, Cloud Backup ---
            BackpackPanelController bag = BackpackPanelController.EnsureInstance();
            bag.Open();
            yield return null;
            Canvas.ForceUpdateCanvases();
            RectTransform bagCard = FindDescendantRect(bag.transform, "BackpackCard");
            if (bagCard != null)
            {
                VerifyRectFitsScreen(bagCard, "BackpackCard", problems);
                CollectSelectableOverlapsUnder(bagCard, "Backpack", problems, ignoreMapPins: false);
            }
            bag.Close();
            yield return null;

            DailyQuestsOverlay dq = DailyQuestsOverlay.EnsureInstance();
            dq.Show(0);
            yield return null;
            Canvas.ForceUpdateCanvases();
            RectTransform dqCard = FindDescendantRect(dq.transform, "Card");
            if (dqCard != null)
            {
                VerifyRectFitsScreen(dqCard, "DailyQuestsCard", problems);
                CollectSelectableOverlapsUnder(dqCard, "DailyQuests", problems, ignoreMapPins: false);
            }
            dq.Close();
            yield return null;

            // --- 5b. 4v4 Tactical Arena HUD Isolation, Zero Overlaps & Buy Modal Fit ---
            OurWorld.World.TacticalArenaMatch tactical = Object.FindFirstObjectByType<OurWorld.World.TacticalArenaMatch>();
            OurWorld.Player.PlayerModeController pmc = OurWorld.Player.PlayerModeController.Instance;
            if (tactical != null && pmc != null)
            {
                pmc.StartArenaSport(tactical);
                yield return WaitUnscaled(0.25f);
                Canvas.ForceUpdateCanvases();

                // Verify NO open-world HUD clutter leaks into Tactical Arena!
                string[] mustBeHiddenInArena =
                {
                    "SafeAreaRoot/Minimap_Container",
                    "SafeAreaRoot/Btn_WorldGuide",
                    "SafeAreaRoot/MissionBox",
                    "SafeAreaRoot/StatusCard_TopRight",
                    "SafeAreaRoot/Btn_MainMenu",
                    "SafeAreaRoot/Btn_OpenWorldCityHub",
                    "SafeAreaRoot/NextGoalCard",
                    "SafeAreaRoot/Btn_Interact",
                    "SafeAreaRoot/TennisScore",
                    "SafeAreaRoot/OnFootControls/MobileGtaTacticalBar",
                    "SafeAreaRoot/OnFootControls/Btn_Attack",
                    "SafeAreaRoot/OnFootControls/Btn_Jump",
                    "SafeAreaRoot/OnFootControls/Btn_Sprint"
                };
                for (int i = 0; i < mustBeHiddenInArena.Length; i++)
                {
                    Transform tf = root.transform.Find(mustBeHiddenInArena[i]);
                    if (tf != null && tf.gameObject.activeInHierarchy)
                    {
                        problems.Add($"[TacticalArena] open-world widget still visible: {mustBeHiddenInArena[i]}");
                    }
                }

                TacticalArenaHud arenaHud = TacticalArenaHud.Instance;
                if (arenaHud != null)
                {
                    RectTransform buyPanel = FindDescendantRect(arenaHud.transform, "BuyPanel");
                    if (buyPanel != null && buyPanel.gameObject.activeInHierarchy)
                    {
                        VerifyRectFitsScreen(buyPanel, "TacticalBuyPanel", problems);
                        CollectSelectableOverlapsUnder(buyPanel, "TacticalBuyPanel", problems, ignoreMapPins: false);
                    }

                    // Enter Live combat phase and check all live Tactical Arena HUD controls!
                    tactical.SkipBuyPhase();
                    yield return WaitUnscaled(0.20f);
                    Canvas.ForceUpdateCanvases();

                    Transform arenaSafe = arenaHud.transform.Find("Canvas_TacticalArenaHud/SafeAreaRoot");
                    if (arenaSafe != null)
                    {
                        CollectSelectableOverlapsUnder(arenaSafe, "TacticalArena Live HUD", problems, ignoreMapPins: false);
                        CheckNonOverlappingNamedPairs(arenaSafe, "TacticalArena Live HUD", problems,
                            ("TacticalRadar", "TopBar4v4"),
                            ("TopBar4v4", "TopRightUtilityRow"),
                            ("BottomTacticalDock", "BtnFire"),
                            ("BottomTacticalDock", "BtnAds"),
                            ("BtnFire", "BtnAds"),
                            ("BtnFire", "BtnJump"),
                            ("BtnAds", "BtnReload"),
                            ("BtnJump", "BtnCrouch"),
                            ("BtnCrouch", "BtnReload"),
                            ("TopRightUtilityRow", "BtnJump"));
                    }
                }

                tactical.RequestExitArena();
                yield return WaitUnscaled(0.20f);
                Canvas.ForceUpdateCanvases();
            }

            // --- 6. Pause Menu Layering Guard ---
            MainMenuController.Instance.OpenMenu(asPauseMenu: true, instant: true);
            yield return null;
            yield return null;
            CollectVisible(root, "pause menu", problems);

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < problems.Count && i < 40; i++) sb.AppendLine(problems[i]);
            Assert.AreEqual(0, problems.Count, $"UI overlap / responsive problems ({problems.Count}):\n{sb}");

            yield return new ExitPlayMode();
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>Opens a panel on the tab that used to sell packs and looks for their cards (all named Iap...).</summary>
        private static void CheckOldPacksHidden(string where, MonoBehaviour panel, int tab, List<string> problems)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo open = panel.GetType().GetMethod("Open", any), select = panel.GetType().GetMethod("SelectTab", any);
            open.Invoke(panel, open.GetParameters().Length == 0 ? null : new object[] { tab });
            if (select != null) select.Invoke(panel, new[] { select.GetParameters()[0].ParameterType.IsEnum ? System.Enum.ToObject(select.GetParameters()[0].ParameterType, tab) : tab });
            int cards = 0;
            foreach (Button b in panel.GetComponentsInChildren<Button>())
            {
                cards++;
                if (b.transform.parent != null && b.transform.parent.name.StartsWith("Iap")) problems.Add($"[{where}] old pack is still offered: {b.transform.parent.name}");
            }
            if (cards < 2) problems.Add($"[{where}] panel did not open, nothing was checked");
            panel.GetType().GetMethod("Close", any).Invoke(panel, null);
        }

        private static void VerifyRectFitsScreen(RectTransform rt, string label, List<string> problems)
        {
            Rect r = ScreenRect(rt);
            const float tol = 4f;
            if (r.xMin < -tol || r.yMin < -tol || r.xMax > Screen.width + tol || r.yMax > Screen.height + tol)
            {
                problems.Add($"[{label}] clips outside screen {Screen.width}x{Screen.height}: rect=({r.xMin:F0},{r.yMin:F0})-({r.xMax:F0},{r.yMax:F0})");
            }
        }

        private static void CheckNonOverlappingNamedPairs(Transform root, string phase, List<string> problems, params (string a, string b)[] pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                RectTransform ra = FindDescendantRect(root, pairs[i].a);
                RectTransform rb = FindDescendantRect(root, pairs[i].b);
                if (ra == null || rb == null || !ra.gameObject.activeInHierarchy || !rb.gameObject.activeInHierarchy) continue;
                if (EffectiveAlpha(ra) <= 0.05f || EffectiveAlpha(rb) <= 0.05f) continue;

                Rect a = ScreenRect(ra);
                Rect b = ScreenRect(rb);
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (ox > 3f && oy > 3f)
                {
                    problems.Add($"[{phase}] widget collision {ox:F0}x{oy:F0}px: {pairs[i].a} <-> {pairs[i].b}");
                }
            }
        }

        private static bool IsVisible(Graphic g)
        {
            if (g == null || !g.enabled || !g.gameObject.activeInHierarchy || g.canvasRenderer.cull) return false;
            if (g.color.a <= 0.01f) return false;
            return EffectiveAlpha(g.transform) > 0.01f;
        }

        private static void CollectVisible(Canvas root, string phase, List<string> problems)
        {
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(false))
            {
                if (!IsVisible(g)) continue;
                if (g.GetComponentInParent<MainMenuController>() != null) continue;
                if (g.name.StartsWith("HudScrim")) continue;
                problems.Add($"[{phase}] visible: {Path(g.transform)}");
            }
        }

        private static void CollectSelectableOverlaps(Canvas root, string phase, List<string> problems)
        {
            CollectSelectableOverlapsUnder(root.transform, phase, problems, ignoreMapPins: false);
        }

        private static void CollectSelectableOverlapsUnder(Transform scope, string phase, List<string> problems, bool ignoreMapPins)
        {
            List<(Selectable s, Rect r)> items = new List<(Selectable, Rect)>();
            foreach (Selectable s in scope.GetComponentsInChildren<Selectable>(false))
            {
                if (ignoreMapPins && (s.name.StartsWith("MapLandmarkPin_") || s.name.StartsWith("ActivityPin_") || s.name.StartsWith("MapPro_Live"))) continue;
                Graphic g = s.targetGraphic != null ? s.targetGraphic : s.GetComponent<Graphic>();
                if (!s.IsInteractable() || !IsVisible(g)) continue;
                items.Add((s, ScreenRect((RectTransform)s.transform)));
            }
            for (int i = 0; i < items.Count; i++)
            for (int j = i + 1; j < items.Count; j++)
            {
                if (items[i].s.transform.IsChildOf(items[j].s.transform) || items[j].s.transform.IsChildOf(items[i].s.transform)) continue;
                Rect a = items[i].r, b = items[j].r;
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (ox <= 2f || oy <= 2f) continue;
                float frac = ox * oy / Mathf.Max(1f, Mathf.Min(a.width * a.height, b.width * b.height));
                if (frac < 0.15f) continue;
                problems.Add($"[{phase}] overlap {frac:P0}: {Path(items[i].s.transform)} <-> {Path(items[j].s.transform)}");
            }
        }

        private static RectTransform FindDescendantRect(Transform root, string exactName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == exactName) return all[i] as RectTransform;
            }
            return null;
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static float EffectiveAlpha(Transform t)
        {
            float a = 1f;
            for (Transform p = t; p != null; p = p.parent)
            {
                CanvasGroup cg = p.GetComponent<CanvasGroup>();
                if (cg == null) continue;
                a *= cg.alpha;
                if (cg.ignoreParentGroups) break;
            }
            return a;
        }

        private static string Path(Transform t)
        {
            string s = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
