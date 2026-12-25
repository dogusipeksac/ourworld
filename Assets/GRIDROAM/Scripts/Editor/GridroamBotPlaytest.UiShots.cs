#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode uishots: opens every menu panel and saves one picture of each to Logs/UiShots (-uiOnly name filters, -uiLang en).</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_uishots()
        {
            yield return FishBoot();
            _context = "ui shots";
            Directory.CreateDirectory("Logs/UiShots");
            if (LocalizationService.Instance != null) LocalizationService.Instance.LoadLanguage(Arg("-uiLang", "tr"));
            string only = Arg("-uiOnly", "");
            SaveData d = SaveManager.Instance.Data;
            d.money = Mathf.Max(d.money, 12500);

            PlayerBackpackInventory bag = PlayerBackpackInventory.EnsureInstance();
            (string, string, string, ConsumeAnimKind, ShopPropVisual)[] goods =
            {
                ("ui_fruit", "Meyve Çantası", "Fruit Bag", ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit), ("ui_simit", "Çıtır Simit", "Crispy Simit", ConsumeAnimKind.EatFood, ShopPropVisual.Simit),
                ("ui_water", "Soğuk Maden Suyu", "Sparkling Water", ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle), ("ui_toast", "Kaşarlı Tost", "Cheese Toast", ConsumeAnimKind.EatFood, ShopPropVisual.ToastSandwich),
                ("ui_tea", "Demli Çay", "Turkish Tea", ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishTea), ("ui_vitamin", "Vitamin Takviyesi", "Vitamin Pack", ConsumeAnimKind.EatFood, ShopPropVisual.MedicineBox),
                ("ui_ice", "Dondurma", "Ice Cream", ConsumeAnimKind.EatFood, ShopPropVisual.IceCreamCone),
            };
            if (Arg("-uiEmptyBag", "0") == "0") foreach (var g in goods) bag.AddItem(g.Item1, g.Item2, g.Item3, 2, 22f, 12f, 4f, g.Item4, g.Item5);
            object shops = null;
            HamidiyeMallInteractionHandler mallSystem = Object.FindFirstObjectByType<HamidiyeMallInteractionHandler>(FindObjectsInactive.Include);
            if (mallSystem != null)
            {
                Type mt = typeof(HamidiyeMallInteractionHandler);
                FieldInfo cf = mt.GetField("_catalogs", BindingFlags.NonPublic | BindingFlags.Instance);
                if (cf.GetValue(mallSystem) == null) mt.GetMethod("BuildAllAtlasparkCatalogs", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mallSystem, null);
                shops = cf.GetValue(mallSystem);
            }
            var malls = shops as System.Collections.Generic.Dictionary<string, MallShopCatalog>;

            var shots = new (string name, Action open, Action close)[]
            {
                ("hud", () => { }, () => { }),
                ("whatsnew0", () => ReleaseNotesService.Instance.ShowNow(), null),
                ("whatsnew1", () => Object.FindFirstObjectByType<WhatsNewOverlay>().GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == "Btn_Next").onClick.Invoke(), WhatsNewOverlay.Hide),
                ("backpack", () => BackpackPanelController.EnsureInstance().Open(), () => BackpackPanelController.Instance.Close()),
                ("phone_map", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.SelectTab(0); }, null),
                ("phone_jobs", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.SelectTab(1); }, null),
                ("phone_stats", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.SelectTab(2); }, null),
                ("phone_feedback", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.SelectTab(3); }, null),
                ("phone_goals", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.OpenGoalsSheet(); }, () => PhonePanelController.Instance.Close()),
                ("phone_mapfar", () => { PhonePanelController.Instance.Open(); PhonePanelController.Instance.SelectTab(0); typeof(PhonePanelController).GetMethod("AdjustMapZoom", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(PhonePanelController.Instance, new object[] { -1.5f }); }, null),
                ("phone_maproute", () => { PhonePanelController.Instance.SelectTab(0); PhonePanelController.Instance.SetCustomWaypoint(new Vector3(182f, .2f, 0f), "Aydos Çiftliği"); InvokePrivate(PhonePanelController.Instance, "ShowMapOverview"); }, null),
                ("phone_activities", () => InvokePrivate(PhonePanelController.Instance, "OpenActivitySheet"), () => PhonePanelController.Instance.Close()),
                ("fishpanel0", () => OurWorld.Fishing.FishingPanel.Open(OurWorld.Fishing.FishingPanel.Tab.Tackle), OurWorld.Fishing.FishingPanel.Close),
                ("fishpanel1", () => OurWorld.Fishing.FishingPanel.Open(OurWorld.Fishing.FishingPanel.Tab.Bait), OurWorld.Fishing.FishingPanel.Close),
                ("fishpanel3", () => OurWorld.Fishing.FishingPanel.Open(OurWorld.Fishing.FishingPanel.Tab.Species), OurWorld.Fishing.FishingPanel.Close),
                ("fishmarket1", () => FishMarketPanelController.EnsureInstance().Open(1), null),
                ("fishmarket2", () => FishMarketPanelController.EnsureInstance().Open(2), () => FishMarketPanelController.EnsureInstance().Close()),
                ("missions0", () => MissionHubPanel.OpenToTab(0), null),
                ("missions1", () => MissionHubPanel.OpenToTab(1), null),
                ("missions2", () => MissionHubPanel.OpenToTab(2), () => MissionHubPanel.EnsureInstance().Close()),
                ("sandbox0", () => OpenWorldSandboxHubPanel.OpenToTab(0), null),
                ("sandbox1", () => OpenWorldSandboxHubPanel.OpenToTab(1), null),
                ("sandbox2", () => OpenWorldSandboxHubPanel.OpenToTab(2), null),
                ("sandbox3", () => OpenWorldSandboxHubPanel.OpenToTab(3), null),
                ("sandbox4", () => OpenWorldSandboxHubPanel.OpenToTab(4), () => OpenWorldSandboxHubPanel.Instance.Close()),
                ("quests0", () => DailyQuestsOverlay.EnsureInstance().Show(0), null),
                ("quests1", () => DailyQuestsOverlay.EnsureInstance().Show(1), () => DailyQuestsOverlay.EnsureInstance().Close()),
                ("sports", () => SportsCareerHubPanel.EnsureInstance().Open(0), () => SportsCareerHubPanel.EnsureInstance().Close()),
                ("farm", () => FarmPanelController.EnsureInstance().Open(), () => FarmPanelController.EnsureInstance().Close()),
                ("agro", () => OurWorld.Agro.AgroPanel.Open(), SimPanel.CloseCurrent),
                ("fishmarket", () => FishMarketPanelController.EnsureInstance().Open(), () => FishMarketPanelController.EnsureInstance().Close()),
                ("bank", () => BankAtmPanelController.EnsureInstance().Open("Mahalle Bankası", null, Mode), () => BankAtmPanelController.EnsureInstance().Close()),
                ("decor", () => HomeDecorPanelController.EnsureInstance().Open(), () => HomeDecorPanelController.EnsureInstance().Close()),
                ("valet", () => ValetCareerHubPanel.EnsureInstance().Open(), () => ValetCareerHubPanel.EnsureInstance().Close()),
                ("mall_shop", () => MallUiPanels.EnsureInstance().ShowShopMenuModal(malls.Values.First(), Mode.FootController.transform), null),
                ("mall_lift", () => MallUiPanels.EnsureInstance().ShowElevatorModal(0, _ => { }), null),
                ("mall_cinema", () => MallUiPanels.EnsureInstance().ShowCinemaModal(_ => { }), null),
                ("mall_boutique", () => MallUiPanels.EnsureInstance().ShowBoutiqueModal(), () => MallUiPanels.EnsureInstance().Close()),
                ("shop_bakkal", () => ShopMenuPanel.Instance.Open("shop_bakkal"), () => ShopMenuPanel.Instance.Close()),
                ("tuning", () => OurWorld.Automotive.TuningPanel.Open(0), SimPanel.CloseCurrent),
                ("service", () => OurWorld.Automotive.ServicePanel.Open(0), SimPanel.CloseCurrent),
                ("business", () => OurWorld.Automotive.BusinessPanel.Open(false), SimPanel.CloseCurrent),
                ("store", PremiumStorePanel.OpenStore, () => PremiumStorePanel.Instance.Close()),
                ("cloud", () => CloudBackupOverlay.EnsureInstance().Open(), () => CloudBackupOverlay.EnsureInstance().Close()),
                ("menu", () => MainMenuController.Instance.OpenMenu(true, true), null),
                ("menu_districts", () => { MainMenuController.Instance.OpenMenu(true, true); MainMenuController.Instance.OpenDrawer(MenuDrawer.Districts, true); }, null),
                ("menu_settings", () => { MainMenuController.Instance.OpenMenu(true, true); MainMenuController.Instance.OpenDrawer(MenuDrawer.Settings, true); }, null),
                ("menu_sports", () => { MainMenuController.Instance.OpenMenu(true, true); MainMenuController.Instance.OpenDrawer(MenuDrawer.Sports, true); }, null),
                ("menu_sims", () => { MainMenuController.Instance.OpenMenu(true, true); MainMenuController.Instance.OpenDrawer(MenuDrawer.Simulations, true); }, () => MainMenuController.Instance.ResumeOrEnterWorld()),
                ("menu_title", () => { d.hasSeenStoryIntro = false; d.completedMissionIds.Clear(); d.discoveredLandmarkIds.Clear(); d.totalPlayTimeSeconds = 0f; MainMenuController.Instance.OpenMenu(false, true); }, null),
                ("menu_districts_new", () => { MainMenuController.Instance.OpenDrawer(MenuDrawer.Districts, true); }, () => MainMenuController.Instance.OpenDrawer(MenuDrawer.None, true)),
                ("menu_prologue", () => { MainMenuController.Instance.ResumeOrEnterWorld(); }, () => StoryIntroOverlay.DismissIfShowing()),
            };
            foreach (var s in shots)
            {
                if (only.Length > 0 && !only.Split(',').Any(o => s.name.StartsWith(o))) continue;
                _context = "ui " + s.name;
                string err = null;
                try { s.open(); } catch (Exception e) { err = e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(); }
                if (err != null) { Bug(s.name + ": " + err); continue; }
                yield return 1.1f;
                FishShot("UiShots/" + s.name);
                if (s.name == "menu_prologue" && Arg("-uiFilm", "0") == "1")
                {
                    for (int shot = 2; shot <= 4; shot++)
                    {
                        float threshold = (shot - .65f) / 4f;
                        yield return FishUntil(() => StoryIntroOverlay.IsShowing &&
                            ((UnityEngine.UI.Image)Priv(StoryIntroOverlay.Instance, "_progressFill")).fillAmount >= threshold, 15f);
                        FishShot("UiShots/menu_prologue_" + shot);
                    }
                    yield return FishUntil(() => !StoryIntroOverlay.IsShowing, 12f);
                    yield return .6f;
                    FishShot("UiShots/menu_handover");
                    Expect(!StoryIntroOverlay.IsShowing && d.hasSeenStoryIntro && PhonePanelController.Instance.HasCustomWaypoint,
                        "Prologue ended with GPS");

                    var menu = MainMenuController.Instance;
                    var phone = PhonePanelController.Instance;
                    for (int route = 0; route < 3; route++)
                    {
                        phone.ClearCustomWaypoint();
                        Vector3 origin = Mode.ActiveWorldPosition;
                        menu.OpenMenu(false, true);
                        yield return .4f;
                        if (route == 0)
                        {
                            FishShot("UiShots/menu_continue");
                            menu.ResumeOrEnterWorld();
                        }
                        else if (route == 1) menu.EnterWorldAtDistrict(1);
                        else menu.EnterWorldAtSimulation(0);
                        yield return FishUntil(() => !MainMenuController.IsMenuActive, 8f);
                        Vector3 delta = Mode.ActiveWorldPosition - origin;
                        delta.y = 0f;
                        if (delta.sqrMagnitude > .25f || MainMenuController.IsMenuActive ||
                            StoryIntroOverlay.IsShowing || (route != 0 && !phone.HasCustomWaypoint))
                            Bug("Menu entry " + route + " failed, displacement " + delta);
                        else Note("ok: menu entry " + route + " without relocation");
                    }
                }
                yield return 0.1f;
                try { s.close?.Invoke(); } catch (Exception e) { Bug(s.name + " close: " + e.Message); }
                yield return 0.3f;
            }
            Note("uishots finished");
        }

        /// <summary>-botMode uitap: works the garden and the fish market through their cards, then the phone map and job cards.</summary>
        private static IEnumerator Play_uitap()
        {
            yield return FishBoot();
            _context = "ui tap";
            SaveData d = SaveManager.Instance.Data;
            d.money = 60000;
            int errors = 0;
            Application.LogCallback watch = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) { errors++; Bug("log: " + msg.Split('\n')[0] + " @ " + stack.Split('\n').FirstOrDefault(l => l.Contains("OurWorld"))); } };
            Application.logMessageReceived += watch;

            Button Find(Transform root, string card, string button) => root.GetComponentsInChildren<Transform>().Where(t => t.name == card).SelectMany(t => t.GetComponentsInChildren<Button>()).FirstOrDefault(b => b.name == button && b.interactable);
            bool Tap(Transform root, string card, string button)
            {
                Button b = Find(root, card, button);
                if (b == null) { Bug($"no live button {card}/{button}"); return false; }
                b.onClick.Invoke();
                return true;
            }

            FarmPanelController farm = FarmPanelController.EnsureInstance();
            farm.Open(); yield return .3f;
            FarmPlotInteractable[] plots = Object.FindObjectsByType<FarmPlotInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int bare = plots.Count(p => p.CurrentCrop == FarmCropType.None);
            // The character walks over and does the work while the panel is closed.
            Tap(farm.transform, "PlantAll", "Btn2"); yield return FishUntil(() => plots.All(p => p.CurrentCrop != FarmCropType.None), 25f);
            farm.Open(); yield return 1.2f;
            int bareAfter = plots.Count(p => p.CurrentCrop == FarmCropType.None);
            Expect(bareAfter < bare, $"plant all: {bare} bare plots -> {bareAfter}");
            if (plots.Any(p => p.CurrentCrop != FarmCropType.None && !p.IsRipe && !p.IsWatered)) { Tap(farm.transform, "Water", "BtnAct"); yield return FishUntil(() => !plots.Any(p => p.CurrentCrop != FarmCropType.None && !p.IsRipe && !p.IsWatered), 25f); }
            yield return 1f; farm.Open(); yield return .3f;
            Expect(!plots.Any(p => p.CurrentCrop != FarmCropType.None && !p.IsRipe && !p.IsWatered), "all planted plots are watered");
            FarmItems.Add(d, FarmItem.Tomato, 5); FarmItems.Add(d, FarmItem.Olive, 2);
            InvokeTab(farm, "SelectTab", 2); yield return .3f;
            int oil = FarmItems.Count(d, FarmItem.OliveOil), cash = d.money, tom = FarmItems.Count(d, FarmItem.Tomato);
            Tap(farm.transform, "QuickCraft_OliveOil", "BtnAct"); yield return 1.2f;
            Expect(FarmItems.Count(d, FarmItem.OliveOil) == oil + 1, "olive oil made");
            Tap(farm.transform, "Item_Tomato", "Btn1"); yield return 1.2f;
            Expect(FarmItems.Count(d, FarmItem.Tomato) == tom - 1 && d.money > cash, $"one tomato sold, {cash} -> {d.money} ₺");
            Tap(farm.transform, "MarketSellAllBtn", "BtnAct"); yield return 1.2f;
            Expect(FarmEconomyManager.GetTotalProduceCount() == 0, "everything sold");
            InvokeTab(farm, "SelectTab", 3); yield return .3f;
            int fert = d.invFertilizer;
            Tap(farm.transform, "BuyFert", "BtnAct"); yield return .3f;
            Expect(d.invFertilizer > fert, "fertilizer bought");
            InvokeTab(farm, "SelectTab", 1); yield return .3f;
            string seed = FarmEconomyManager.SelectedCropSpec.NameEn;
            Transform other = farm.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("Seed_") && t.GetComponentsInChildren<Button>().Any(b => b.name == "BtnAct" && b.interactable));
            if (other != null) Tap(farm.transform, other.name, "BtnAct");
            Expect(FarmEconomyManager.SelectedCropSpec.NameEn != seed, $"seed changed: {seed} -> {FarmEconomyManager.SelectedCropSpec.NameEn}");
            farm.Close(); yield return .3f;

            FishMarketPanelController market = FishMarketPanelController.EnsureInstance();
            market.Open(); yield return .3f;
            FishingSimulationEconomy.GetActiveRestaurantOrder(out int want, out int need, out _);
            d.fishSpeciesCounts[want] += need + 3; d.fishBestWeights[want] = 1.5f;
            yield return 1.3f;
            cash = d.money;
            Tap(market.transform, "Order", "BtnAct"); yield return 1.2f;
            Expect(d.money > cash, $"restaurant order paid {d.money - cash} ₺");
            cash = d.money; int left = d.fishSpeciesCounts[want];
            Tap(market.transform, "Fish_" + want, "Btn1"); yield return 1.2f;
            Expect(d.fishSpeciesCounts[want] == left - 1 && d.money > cash, "one fish sold");
            Tap(market.transform, "Cooler", "BtnAct"); yield return 1.2f;
            Expect(FishingSimulationEconomy.GetCoolerFishCount() == 0, "cooler sold");
            InvokeTab(market, "SelectTab", 1); yield return .3f;
            int harpoon = FishingSimulationEconomy.HarpoonLevel;
            Tap(market.transform, "Harpoon", "BtnAct"); yield return .3f;
            Expect(FishingSimulationEconomy.HarpoonLevel == harpoon + 1, "harpoon upgraded");
            market.Close(); yield return .3f;

            PhonePanelController phone = PhonePanelController.Instance;
            phone.Open(); phone.SelectTab(0); yield return .8f;
            foreach (Button pin in phone.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("MapLandmarkPin_")).ToArray()) pin.onClick.Invoke();
            Expect(phone.HasCustomWaypoint, "map pin sets the route"); yield return .8f;
            Transform row = phone.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "QuickRegionRow_2");
            row?.GetComponent<Button>().onClick.Invoke(); yield return .8f;
            Expect((phone.CustomWaypointPosition - new Vector3(182f, .2f, 0f)).magnitude < 1f, "farm chosen in the list of places");
            phone.SelectTab(1); yield return .3f;
            phone.GetComponentsInChildren<Button>().First(b => b.transform.parent.name == "JobRow_2").onClick.Invoke(); yield return .3f;
            Expect(!phone.IsOpen && phone.HasCustomWaypoint, "job card marks the place and closes the phone");
            yield return .3f;
            Expect(!Mode.IsModalLocked, "no lock left behind");
            Application.logMessageReceived -= watch;
            Expect(errors == 0, errors + " errors while tapping");
            Note("uitap finished");
        }

        private static void InvokeTab(object panel, string method, int tab)
        {
            MethodInfo m = panel.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m.Invoke(panel, new[] { Enum.ToObject(m.GetParameters()[0].ParameterType, tab) });
        }
    }
}
#endif
