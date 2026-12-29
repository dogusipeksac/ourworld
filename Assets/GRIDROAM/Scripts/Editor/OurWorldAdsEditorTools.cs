using System.Collections.Generic;
using System.IO;
using OurWorld.Core.Ads;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Editor utilities for inspecting and validating the Google AdMob + UMP + ATT infrastructure
    /// across Android and iOS without modifying active gameplay scenes.
    /// </summary>
    public static class OurWorldAdsEditorTools
    {
        private const string ConfigAssetPath = "Assets/GRIDROAM/Resources/AdMobConfig.json";
        private const string AndroidBridgePath = "Assets/GRIDROAM/Native/Android/OurWorldAdMobBridge.java.txt";
        private const string IosBridgePath = "Assets/Plugins/iOS/OurWorldAdMob.mm";

        [MenuItem("OurWorld/Monetization/1. Open AdMobConfig.json", priority = 10)]
        public static void OpenAdMobConfig()
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigAssetPath);
            if (asset == null)
            {
                Debug.LogError($"[OurWorldAds] Missing {ConfigAssetPath}");
                return;
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            AssetDatabase.OpenAsset(asset);
        }

        [MenuItem("OurWorld/Monetization/2. Validate AdMob Infrastructure (Android + iOS)", priority = 11)]
        public static void ValidateAdMobInfrastructure()
        {
            List<string> ok = new List<string>();
            List<string> warn = new List<string>();

            if (File.Exists(ConfigAssetPath)) ok.Add($"Config dosyası mevcut: {ConfigAssetPath}");
            else warn.Add($"Config dosyası eksik: {ConfigAssetPath}");

            if (File.Exists(AndroidBridgePath)) ok.Add($"Android Native Köprüsü (Java / GMA v25 + UMP v4): {AndroidBridgePath}");
            else warn.Add($"Android Native Köprüsü eksik: {AndroidBridgePath}");

            if (File.Exists(IosBridgePath)) ok.Add($"iOS Native Köprüsü (ObjC++ / GMA v13 + UMP v3 + ATT): {IosBridgePath}");
            else warn.Add($"iOS Native Köprüsü eksik: {IosBridgePath}");

            AdMobConfig cfg = AdMobConfig.LoadFromResources();
            if (!cfg.enabled)
            {
                ok.Add("Durum: PASİF (enabled=false) — oyun içi reklam isteği, UMP/ATT veya native SDK enjeksiyonu kapalı.");
            }
            else
            {
                ok.Add("Durum: ETKİN (enabled=true) — Android Gradle & iOS SPM build sırasında otomatik bağlanır.");
                if (cfg.useTestIds)
                {
                    warn.Add("useTestIds=true (Google resmi test ID'leri aktif). Store yayını öncesi gerçek ID'leri girip false yap.");
                }
                else
                {
                    CheckProdId(cfg.HasProductionAppId(false), "Android App ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Rewarded, false), "Android Rewarded Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Interstitial, false), "Android Interstitial Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.RewardedInterstitial, false), "Android Rewarded Interstitial Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Banner, false), "Android Banner Unit ID", ok, warn);

                    CheckProdId(cfg.HasProductionAppId(true), "iOS App ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Rewarded, true), "iOS Rewarded Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Interstitial, true), "iOS Interstitial Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.RewardedInterstitial, true), "iOS Rewarded Interstitial Unit ID", ok, warn);
                    CheckProdId(cfg.HasProductionUnitId(AdFormat.Banner, true), "iOS Banner Unit ID", ok, warn);
                }

                warn.Add("Store Hatırlatması: enabled=true ile yayınlamadan önce Google Play Data Safety ('Reklam içerir: Evet') ve App Store PrivacyInfo.xcprivacy / App Privacy beyanlarını reklam verilerine göre güncelle.");
            }

            string report = "=== OURWORLD ADMOB ALTYAPI DOĞRULAMA ===\n\n" +
                            "HAZIR (" + ok.Count + "):\n- " + string.Join("\n- ", ok) +
                            (warn.Count > 0 ? "\n\nDİKKAT (" + warn.Count + "):\n- " + string.Join("\n- ", warn) : string.Empty);

            Debug.Log(report);
            EditorUtility.DisplayDialog("OurWorld — AdMob Altyapı Doğrulaması", report, "Tamam");
        }

        private static void CheckProdId(bool valid, string label, List<string> ok, List<string> warn)
        {
            if (valid) ok.Add($"{label}: Tanımlı.");
            else warn.Add($"{label}: Eksik veya geçersiz format!");
        }
    }
}
