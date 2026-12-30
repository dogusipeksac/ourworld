using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OurWorld.Core.Ads;
using UnityEngine;

namespace OurWorld.Tests
{
    public class AdsInfrastructureTests
    {
        [Test]
        public void AdMobConfig_DefaultResource_IsEnabledWithProductionIds()
        {
            AdMobConfig cfg = AdMobConfig.LoadFromResources();
            Assert.IsNotNull(cfg);
            Assert.IsTrue(cfg.enabled, "AdMob must be enabled for optional rewarded placements (e.g. farm construction speedup)");
            Assert.IsFalse(cfg.useTestIds, "AdMobConfig.json stores production Android & iOS unit IDs");
            Assert.IsTrue(cfg.autoInitializeOnBoot, "Ads should auto-init on boot to preload optional rewarded placements");
            Assert.AreEqual(200, OurWorld.UI.FastTravelChoiceModal.CashTeleportCost, "Optional taxi ride fare remains 200 TL");
            Assert.AreEqual("rewarded_agro_construction_speedup", AdPlacements.RewardedAgroConstructionSpeedup);

            // Android production IDs
            Assert.IsTrue(cfg.HasProductionAppId(false));
            Assert.AreEqual("ca-app-pub-1381327816086955~4388722869", cfg.ResolveAppId(RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1381327816086955/2277564844", cfg.ResolveUnitId(AdFormat.Banner, AdPlacements.BannerDefault, RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1381327816086955/9297792432", cfg.ResolveUnitId(AdFormat.Interstitial, AdPlacements.InterstitialDefault, RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1381327816086955/6445086748", cfg.ResolveUnitId(AdFormat.RewardedInterstitial, AdPlacements.RewardedInterstitialDefault, RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1381327816086955/5318661156", cfg.ResolveUnitId(AdFormat.Rewarded, AdPlacements.RewardedDefault, RuntimePlatform.Android));

            // iOS production IDs
            Assert.IsTrue(cfg.HasProductionAppId(true));
            Assert.AreEqual("ca-app-pub-1381327816086955~5286871563", cfg.ResolveAppId(RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1381327816086955/4656316172", cfg.ResolveUnitId(AdFormat.Banner, AdPlacements.BannerDefault, RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1381327816086955/7566596728", cfg.ResolveUnitId(AdFormat.Interstitial, AdPlacements.InterstitialDefault, RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1381327816086955/4445609365", cfg.ResolveUnitId(AdFormat.RewardedInterstitial, AdPlacements.RewardedInterstitialDefault, RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1381327816086955/3220157608", cfg.ResolveUnitId(AdFormat.Rewarded, AdPlacements.RewardedDefault, RuntimePlatform.IPhonePlayer));

            // Test-mode toggle still resolves official Google test IDs cleanly
            cfg.useTestIds = true;
            Assert.AreEqual(AdMobConfig.TestAndroidAppId, cfg.ResolveAppId(RuntimePlatform.Android));
            Assert.AreEqual(AdMobConfig.TestIosAppId, cfg.ResolveAppId(RuntimePlatform.IPhonePlayer));
            Assert.AreEqual(AdMobConfig.TestAndroidRewardedInterstitial, cfg.ResolveUnitId(AdFormat.RewardedInterstitial, AdPlacements.RewardedInterstitialDefault, RuntimePlatform.Android));
            Assert.AreEqual(AdMobConfig.TestIosRewardedInterstitial, cfg.ResolveUnitId(AdFormat.RewardedInterstitial, AdPlacements.RewardedInterstitialDefault, RuntimePlatform.IPhonePlayer));
        }

        [Test]
        public void AdMobConfig_ProductionMode_ResolvesOverridesAndFallbacks()
        {
            AdMobConfig cfg = new AdMobConfig
            {
                enabled = true,
                useTestIds = false,
                androidAppId = "ca-app-pub-1111111111111111~2222222222",
                iosAppId = "ca-app-pub-1111111111111111~3333333333",
                androidRewardedUnitId = "ca-app-pub-1111111111111111/4444444444",
                iosRewardedUnitId = "ca-app-pub-1111111111111111/5555555555",
                placementOverrides = new[]
                {
                    new AdPlacementUnitOverride
                    {
                        placement = AdPlacements.RewardedDoubleJobPayout,
                        androidUnitId = "ca-app-pub-1111111111111111/6666666666",
                        iosUnitId = "ca-app-pub-1111111111111111/7777777777"
                    }
                }
            };

            Assert.IsTrue(cfg.HasProductionAppId(false));
            Assert.IsTrue(cfg.HasProductionAppId(true));
            Assert.AreEqual("ca-app-pub-1111111111111111~2222222222", cfg.ResolveAppId(RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1111111111111111~3333333333", cfg.ResolveAppId(RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1111111111111111/6666666666",
                cfg.ResolveUnitId(AdFormat.Rewarded, AdPlacements.RewardedDoubleJobPayout, RuntimePlatform.Android));
            Assert.AreEqual("ca-app-pub-1111111111111111/7777777777",
                cfg.ResolveUnitId(AdFormat.Rewarded, AdPlacements.RewardedDoubleJobPayout, RuntimePlatform.IPhonePlayer));
            Assert.AreEqual("ca-app-pub-1111111111111111/4444444444",
                cfg.ResolveUnitId(AdFormat.Rewarded, AdPlacements.RewardedFreeFuel, RuntimePlatform.Android));
            // Missing banner unit safely falls back to Google test ID instead of crashing
            Assert.AreEqual(AdMobConfig.TestAndroidBannerUnit,
                cfg.ResolveUnitId(AdFormat.Banner, AdPlacements.BannerDefault, RuntimePlatform.Android));
        }

        [Test]
        public void AdRewardGate_GrantsAtMostOnceRegardlessOfCallbackOrder()
        {
            AdRewardGate gate = new AdRewardGate();
            int grants = 0;

            // Cannot grant before a show begins
            Assert.IsFalse(gate.TryGrantReward(() => grants++));
            Assert.AreEqual(0, grants);

            // Show 1: Normal order (Reward -> duplicate Reward -> Close)
            gate.BeginShow();
            Assert.IsTrue(gate.TryGrantReward(() => grants++));
            Assert.IsFalse(gate.TryGrantReward(() => grants++));
            gate.MarkClosed();
            Assert.AreEqual(1, grants);
            Assert.IsTrue(gate.RewardGrantedThisShow);

            // Show 2: Reversed order (Close -> late Reward -> duplicate Reward)
            gate.BeginShow();
            gate.MarkClosed();
            Assert.IsFalse(gate.RewardGrantedThisShow);
            Assert.IsTrue(gate.TryGrantReward(() => grants++));
            Assert.IsFalse(gate.TryGrantReward(() => grants++));
            Assert.AreEqual(2, grants);

            // Show 3: Closed without reward (user skipped early) -> zero grant
            gate.BeginShow();
            gate.MarkClosed();
            Assert.AreEqual(2, grants);
            Assert.IsFalse(gate.RewardGrantedThisShow);
        }

        [Test]
        public void AdPacingController_EnforcesOnboardingCooldownDailyCapAndAdsRemoved()
        {
            AdPacingController pacing = new AdPacingController
            {
                MonetizationFreeSeconds = 600f,
                InterstitialMinIntervalSeconds = 180f,
                InterstitialDailyCap = 2,
                RewardedCooldownSeconds = 30f,
                RequireMilestoneForInterstitial = true,
                AllowRewardedWhenAdsRemoved = true
            };

            const int day1 = 2026362;
            const int day2 = 2026363;

            // Blocked before milestone and during first 10 minutes
            Assert.AreEqual(AdShowResult.BlockedByPacing, pacing.EvaluateInterstitial(100, 120, day1, true));
            pacing.SetMilestoneReached(true);
            Assert.AreEqual(AdShowResult.BlockedByPacing, pacing.EvaluateInterstitial(200, 599, day1, true));

            // Allowed after 10 minutes + milestone
            Assert.AreEqual(AdShowResult.Completed, pacing.EvaluateInterstitial(1000, 605, day1, true));
            pacing.RecordInterstitialShown(1000, day1);

            // Blocked during 3-minute cooldown
            Assert.AreEqual(AdShowResult.BlockedByPacing, pacing.EvaluateInterstitial(1100, 705, day1, true));

            // Allowed after 3 minutes; second show hits daily cap of 2
            Assert.AreEqual(AdShowResult.Completed, pacing.EvaluateInterstitial(1200, 805, day1, true));
            pacing.RecordInterstitialShown(1200, day1);
            Assert.AreEqual(AdShowResult.BlockedByPacing, pacing.EvaluateInterstitial(2000, 1605, day1, true));

            // Next UTC day resets daily cap
            Assert.AreEqual(AdShowResult.Completed, pacing.EvaluateInterstitial(2000, 1605, day2, true));

            // Rewarded per-placement cooldown is independent per placement
            Assert.AreEqual(AdShowResult.Rewarded, pacing.EvaluateRewarded(AdPlacements.RewardedFreeFuel, 100, true));
            pacing.RecordRewardedShown(AdPlacements.RewardedFreeFuel, 100);
            Assert.AreEqual(AdShowResult.BlockedByPacing, pacing.EvaluateRewarded(AdPlacements.RewardedFreeFuel, 110, true));
            Assert.AreEqual(AdShowResult.Rewarded, pacing.EvaluateRewarded(AdPlacements.RewardedFreeRepair, 110, true));
            Assert.AreEqual(AdShowResult.Rewarded, pacing.EvaluateRewarded(AdPlacements.RewardedFreeFuel, 131, true));

            // Remove Ads disables interstitials & banners while keeping opt-in rewarded available
            pacing.SetAdsRemoved(true);
            Assert.IsFalse(pacing.CanShowBanner());
            Assert.AreEqual(AdShowResult.AdsRemoved, pacing.EvaluateInterstitial(3000, 2605, day2, true));
            Assert.AreEqual(AdShowResult.Rewarded, pacing.EvaluateRewarded(AdPlacements.RewardedFreeFuel, 200, true));
        }

        [Test]
        public void AdInitGate_ConsentAndExponentialBackoff_WorkAsExpected()
        {
            Assert.IsFalse(AdInitGate.CanInitializeSdk(false, false, AdConsentStatus.Obtained));
            Assert.IsFalse(AdInitGate.CanInitializeSdk(true, true, AdConsentStatus.Unknown));
            Assert.IsFalse(AdInitGate.CanInitializeSdk(true, true, AdConsentStatus.Required));
            Assert.IsTrue(AdInitGate.CanInitializeSdk(true, true, AdConsentStatus.Obtained));
            Assert.IsTrue(AdInitGate.CanInitializeSdk(true, true, AdConsentStatus.NotRequired));
            Assert.IsTrue(AdInitGate.CanInitializeSdk(true, false, AdConsentStatus.Unknown));

            Assert.AreEqual(2f, AdInitGate.ComputeRetryDelaySeconds(1, 64f), 0.01f);
            Assert.AreEqual(4f, AdInitGate.ComputeRetryDelaySeconds(2, 64f), 0.01f);
            Assert.AreEqual(64f, AdInitGate.ComputeRetryDelaySeconds(6, 64f), 0.01f);
            Assert.AreEqual(64f, AdInitGate.ComputeRetryDelaySeconds(12, 64f), 0.01f);
        }

        [Test]
        public void OurWorldAdsManager_DormantAndMockLifecycle_RestoresAudioAndTimeScale()
        {
            bool prevAudio = AudioListener.pause;
            float prevScale = Time.timeScale;
            GameObject go = new GameObject("Test_OurWorldAdsManager");
            try
            {
                AudioListener.pause = false;
                Time.timeScale = 1f;

                OurWorldAdsManager mgr = go.AddComponent<OurWorldAdsManager>();
                MockEditorAdProvider mock = new MockEditorAdProvider();

                // 1. Dormant config blocks all ad calls cleanly
                mgr.ConfigureForTesting(new AdMobConfig { enabled = false }, mock);
                mgr.RequestConsentAndInitialize();
                Assert.IsFalse(mgr.IsInitialized);

                AdShowResult dormantResult = AdShowResult.Completed;
                mgr.ShowRewarded(AdPlacements.RewardedFreeFuel, _ => Assert.Fail("Dormant ad must never grant"), r => dormantResult = r);
                Assert.AreEqual(AdShowResult.Disabled, dormantResult);

                // 2. Active config with MockEditorAdProvider: full Consent -> ATT -> Init -> Rewarded/Interstitial/Banner
                AdMobConfig activeCfg = new AdMobConfig
                {
                    enabled = true,
                    useTestIds = true,
                    monetizationFreeSeconds = 0f,
                    interstitialMinIntervalSeconds = 0f,
                    rewardedCooldownSeconds = 0f,
                    requireMilestoneForInterstitial = false
                };
                mock = new MockEditorAdProvider();
                mgr.ConfigureForTesting(activeCfg, mock);
                mgr.RequestConsentAndInitialize();

                Assert.IsTrue(mgr.IsInitialized);
                Assert.IsTrue(mgr.IsRewardedReady(AdPlacements.RewardedFreeFuel));
                Assert.IsTrue(mgr.CanShowInterstitial(AdPlacements.InterstitialMissionComplete));

                // Rewarded normal order
                int rewardCount = 0;
                AdShowResult rewardResult = AdShowResult.Failed;
                mgr.ShowRewarded(AdPlacements.RewardedFreeFuel, _ => rewardCount++, r => rewardResult = r);
                Assert.AreEqual(1, rewardCount);
                Assert.AreEqual(AdShowResult.Rewarded, rewardResult);
                Assert.IsFalse(AudioListener.pause, "AudioListener.pause must be restored after rewarded ad");
                Assert.AreEqual(1f, Time.timeScale, 0.001f, "Time.timeScale must be restored after rewarded ad");

                // Rewarded reversed order (Close arrives before Reward) still grants once
                mock.SimulateReversedRewardOrder = true;
                mgr.ShowRewarded(AdPlacements.RewardedBonusCash, _ => rewardCount++, _ => { });
                Assert.AreEqual(2, rewardCount);
                mock.SimulateReversedRewardOrder = false;

                // Interstitial flow
                AdShowResult interResult = AdShowResult.Failed;
                mgr.ShowInterstitial(AdPlacements.InterstitialMissionComplete, r => interResult = r);
                Assert.AreEqual(AdShowResult.Completed, interResult);
                Assert.IsFalse(AudioListener.pause);
                Assert.AreEqual(1f, Time.timeScale, 0.001f);

                // Rewarded Interstitial flow
                Assert.IsTrue(mgr.IsRewardedInterstitialReady(AdPlacements.RewardedInterstitialBonus));
                AdShowResult rwInterResult = AdShowResult.Failed;
                mgr.ShowRewardedInterstitial(AdPlacements.RewardedInterstitialBonus, _ => rewardCount++, r => rwInterResult = r);
                Assert.AreEqual(3, rewardCount);
                Assert.AreEqual(AdShowResult.Rewarded, rwInterResult);
                Assert.IsFalse(AudioListener.pause);
                Assert.AreEqual(1f, Time.timeScale, 0.001f);

                // Rewarded Farm Construction Speedup placement works cleanly in normal, reversed, and early-dismiss flows
                int agroGrants = 0;
                AdShowResult agroResult = AdShowResult.Failed;
                mgr.ShowRewarded(AdPlacements.RewardedAgroConstructionSpeedup, _ => agroGrants++, r => agroResult = r);
                Assert.AreEqual(1, agroGrants, "RewardedAgroConstructionSpeedup must grant once on normal ad completion");
                Assert.AreEqual(AdShowResult.Rewarded, agroResult);

                mock.SimulateReversedRewardOrder = true;
                mgr.ShowRewarded(AdPlacements.RewardedAgroConstructionSpeedup, _ => agroGrants++, _ => { });
                Assert.AreEqual(2, agroGrants, "RewardedAgroConstructionSpeedup must grant once even when Close arrives before Reward");
                mock.SimulateReversedRewardOrder = false;

                mock.SimulateRewardEarned = false;
                AdShowResult dismissedResult = AdShowResult.Rewarded;
                mgr.ShowRewarded(AdPlacements.RewardedAgroConstructionSpeedup, _ => agroGrants++, r => dismissedResult = r);
                Assert.AreEqual(2, agroGrants, "RewardedAgroConstructionSpeedup must NOT grant when dismissed early");
                Assert.AreEqual(AdShowResult.DismissedWithoutReward, dismissedResult);
                mock.SimulateRewardEarned = true;

                // Banner show / hide / Remove Ads destroys banner
                mgr.ShowBanner(AdPlacements.BannerMenu, AdBannerPosition.Top);
                Assert.IsTrue(mgr.IsBannerVisible);
                Assert.AreEqual(AdBannerPosition.Top, mock.LastBannerPosition);
                mgr.HideBanner();
                Assert.IsFalse(mgr.IsBannerVisible);
                mgr.ShowBanner(AdPlacements.BannerMenu, AdBannerPosition.Bottom);
                Assert.IsTrue(mgr.IsBannerVisible);
                mgr.SetAdsRemoved(true);
                Assert.IsFalse(mgr.IsBannerVisible);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                AudioListener.pause = prevAudio;
                Time.timeScale = prevScale;
            }
        }

        [Test]
        public void OurWorldAdsManager_RealAdNotLoaded_AsksForTestAdOnce()
        {
            Assert.IsTrue(AdMobConfig.LoadFromResources().fallbackToTestAds);
            const string real = "ca-app-pub-1111111111111111/";
            AdMobConfig Cfg(bool fallback) => new AdMobConfig
            {
                enabled = true, useTestIds = false, fallbackToTestAds = fallback, monetizationFreeSeconds = 0f, rewardedCooldownSeconds = 0f, requireMilestoneForInterstitial = false,
                androidRewardedUnitId = real + "1", androidInterstitialUnitId = real + "2", androidRewardedInterstitialUnitId = real + "3", androidBannerUnitId = real + "4"
            };
            GameObject go = new GameObject("Test_AdsFallback");
            try
            {
                OurWorldAdsManager mgr = go.AddComponent<OurWorldAdsManager>();
                foreach (bool fallback in new[] { true, false })
                {
                    MockEditorAdProvider mock = new MockEditorAdProvider();
                    int failed = 0;
                    mock.OnRewardedFailedToLoad += _ => failed++;
                    mgr.ConfigureForTesting(Cfg(fallback), mock);
                    mgr.RequestConsentAndInitialize();
                    Assert.AreEqual(real + "1", mock.LastLoadedRewardedUnitId, "A real ad that loads is never replaced");

                    SetFill(mock, false);
                    mgr.ShowRewarded(AdPlacements.RewardedDefault, _ => { }, _ => { });   // uses the loaded one up
                    failed = 0;
                    mgr.PreloadRewarded();
                    Assert.AreEqual(fallback ? 2 : 1, failed, "real, then the test ad once, then the usual wait");
                    Assert.AreEqual(fallback ? AdMobConfig.TestAndroidRewardedUnit : real + "1", mock.LastLoadedRewardedUnitId);
                    mgr.PreloadRewarded();
                    Assert.AreEqual(fallback ? 4 : 2, failed, "the next try starts with the real ad again");

                    mgr.ShowBanner(AdPlacements.BannerDefault);
                    Assert.AreEqual(fallback ? AdMobConfig.TestAndroidBannerUnit : real + "4", mock.LastBannerUnitId);
                    SetFill(mock, true);
                    mgr.ShowBanner(AdPlacements.BannerDefault);
                    Assert.AreEqual(real + "4", mock.LastBannerUnitId);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void SetFill(MockEditorAdProvider mock, bool on)
        {
            foreach (var p in typeof(MockEditorAdProvider).GetProperties())
                if (p.Name.StartsWith("Simulate", StringComparison.Ordinal) && p.Name.EndsWith("Fill", StringComparison.Ordinal)) p.SetValue(mock, on);
        }

        [Test]
        public void NativeAdMobBridges_ExistAndMatchCSharpCallbackMethods()
        {
            string javaPath = Path.Combine(Application.dataPath, "GRIDROAM/Native/Android/OurWorldAdMobBridge.java.txt");
            string iosPath = Path.Combine(Application.dataPath, "Plugins/iOS/OurWorldAdMob.mm");
            string providerPath = Path.Combine(Application.dataPath, "GRIDROAM/Scripts/Core/Ads/AdMobNativeProvider.cs");

            Assert.IsTrue(File.Exists(javaPath), "Android native AdMob bridge source missing");
            Assert.IsTrue(File.Exists(iosPath), "iOS native AdMob bridge source missing");
            Assert.IsTrue(File.Exists(providerPath), "C# AdMobNativeProvider missing");

            string javaSrc = File.ReadAllText(javaPath);
            string iosSrc = File.ReadAllText(iosPath);
            string csSrc = File.ReadAllText(providerPath);

            // Verify every UnitySendMessage callback name used in Android & iOS bridges exists in AdMobNativeProvider.cs
            MatchCollection javaCallbacks = Regex.Matches(javaSrc, @"sendToUnity\(""([^""]+)""");
            Assert.GreaterOrEqual(javaCallbacks.Count, 12, "Expected Android bridge Unity callbacks");
            foreach (Match m in javaCallbacks)
            {
                string methodName = m.Groups[1].Value;
                Assert.IsTrue(csSrc.Contains("public void " + methodName + "("),
                    $"Android bridge sends '{methodName}' which is missing in AdMobNativeProvider.CallbackReceiver");
            }

            MatchCollection iosCallbacks = Regex.Matches(iosSrc, @"OWSendUnity\(@""([^""]+)""");
            Assert.GreaterOrEqual(iosCallbacks.Count, 10, "Expected iOS bridge Unity callbacks");
            foreach (Match m in iosCallbacks)
            {
                string methodName = m.Groups[1].Value;
                Assert.IsTrue(csSrc.Contains("public void " + methodName + "("),
                    $"iOS bridge sends '{methodName}' which is missing in AdMobNativeProvider.CallbackReceiver");
            }
        }

        [Test]
        public void MainMenuModals_RenderAboveMainMenuCanvasAndBelowSystemOverlays()
        {
            const int whatsNewOrder = 900;
            int menuOrder = OurWorld.UI.MainMenuController.MenuCanvasSortingOrder;

            Assert.Greater(OurWorld.UI.PremiumStorePanel.CanvasSortingOrder, menuOrder,
                "PremiumStorePanel must render above MainMenuController so Mağaza is never hidden behind the menu");
            Assert.Less(OurWorld.UI.PremiumStorePanel.CanvasSortingOrder, whatsNewOrder);

            Assert.Greater(OurWorld.UI.FastTravelChoiceModal.CanvasSortingOrder, menuOrder,
                "FastTravelChoiceModal must render above MainMenuController so travel choices are never covered by the drawer");
            Assert.Less(OurWorld.UI.FastTravelChoiceModal.CanvasSortingOrder, whatsNewOrder);

            Assert.Greater(OurWorld.UI.CloudBackupOverlay.CanvasSortingOrder, menuOrder,
                "CloudBackupOverlay must render above MainMenuController so startup restore prompts are never hidden");
            Assert.Less(OurWorld.UI.CloudBackupOverlay.CanvasSortingOrder, whatsNewOrder);

            // Instantiate live modal UIs in EditMode to verify actual Canvas.sortingOrder and sibling scrim hierarchy
            GameObject ftGo = new GameObject("Test_FastTravelChoiceModal");
            GameObject storeGo = new GameObject("Test_PremiumStorePanel");
            GameObject cloudGo = new GameObject("Test_CloudBackupOverlay");
            try
            {
                var ft = ftGo.AddComponent<OurWorld.UI.FastTravelChoiceModal>();
                InvokeNonPublic(ft, "BuildUi");
                Canvas ftCanvas = ftGo.GetComponent<Canvas>();
                Assert.IsNotNull(ftCanvas, "FastTravelChoiceModal must create a Canvas");
                Assert.Greater(ftCanvas.sortingOrder, menuOrder, "FastTravelChoiceModal Canvas.sortingOrder must exceed MainMenu");

                Transform root = ftGo.transform.Find("ModalRoot");
                Assert.IsNotNull(root, "FastTravelChoiceModal must have ModalRoot");
                Assert.IsNull(root.GetComponent<UnityEngine.UI.Button>(),
                    "ModalRoot must not carry a Button directly so tapping inside TravelCard never bubbles to scrim cancel");
                Transform scrim = root.Find("ScrimBackdrop");
                Assert.IsNotNull(scrim, "ScrimBackdrop sibling must exist");
                Assert.IsNotNull(scrim.GetComponent<UnityEngine.UI.Button>(), "ScrimBackdrop must handle outside-card dismiss");
                Assert.IsNull(FindChildByName(root, "Btn_TeleportAd"), "FastTravelChoiceModal must NOT have a rewarded-ad teleport button");
                Assert.IsNotNull(FindChildByName(root, "Btn_TeleportFree"), "FastTravelChoiceModal must expose free instant teleport button");

                var store = storeGo.AddComponent<OurWorld.UI.PremiumStorePanel>();
                InvokeNonPublic(store, "BuildUi");
                Canvas storeCanvas = storeGo.GetComponentInChildren<Canvas>(true);
                Assert.IsNotNull(storeCanvas, "PremiumStorePanel must create a Canvas");
                Assert.Greater(storeCanvas.sortingOrder, menuOrder, "PremiumStorePanel Canvas.sortingOrder must exceed MainMenu");

                var cloud = cloudGo.AddComponent<OurWorld.UI.CloudBackupOverlay>();
                InvokeNonPublic(cloud, "BuildUi");
                Canvas cloudCanvas = cloudGo.GetComponent<Canvas>();
                Assert.IsNotNull(cloudCanvas, "CloudBackupOverlay must create a Canvas");
                Assert.Greater(cloudCanvas.sortingOrder, menuOrder, "CloudBackupOverlay Canvas.sortingOrder must exceed MainMenu");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ftGo);
                UnityEngine.Object.DestroyImmediate(storeGo);
                UnityEngine.Object.DestroyImmediate(cloudGo);
            }
        }

        private static Transform FindChildByName(Transform parent, string name)
        {
            if (parent == null) return null;
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static void InvokeNonPublic(object target, string methodName)
        {
            var mi = target.GetType().GetMethod(methodName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(mi, $"Expected non-public method {target.GetType().Name}.{methodName}");
            mi.Invoke(target, null);
        }
    }
}
