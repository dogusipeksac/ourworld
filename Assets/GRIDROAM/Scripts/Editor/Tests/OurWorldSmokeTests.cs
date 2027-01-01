using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Fast, deterministic EditMode regression suite guarding localization parity,
    /// Remote Config update decisions, URP shader inclusion, voiceover manifest integrity,
    /// mobile privacy/store compliance, and main scene health.
    /// </summary>
    public sealed class OurWorldSmokeTests
    {
        [Serializable]
        private sealed class LocEntry { public string key; public string value; }
        [Serializable]
        private sealed class LocTable { public LocEntry[] entries; }

        [Serializable]
        private sealed class VoiceAmbientEntry
        {
            public string text;
            public string clipId;
            public string femaleClipId;
            public string elderFemaleClipId;
            public string maleClipId;
            public string elderMaleClipId;
        }
        [Serializable]
        private sealed class VoiceManifestDoc
        {
            public string language;
            public VoiceAmbientEntry[] ambientEntries;
        }

        [Serializable]
        private sealed class HighlightItem
        {
            public string id;
            public string version;
            public string titleTr;
            public string titleEn;
            public string descriptionTr;
            public string descriptionEn;
        }
        [Serializable]
        private sealed class HighlightsDoc
        {
            public string version;
            public int buildCode;
            public HighlightItem[] items;
        }

        [Test]
        public void Localization_TrAndEn_HaveExactKeyParity_AndNoEmptyValues()
        {
            TextAsset trAsset = Resources.Load<TextAsset>("Localization/tr");
            TextAsset enAsset = Resources.Load<TextAsset>("Localization/en");
            Assert.IsNotNull(trAsset, "Resources/Localization/tr.json must exist");
            Assert.IsNotNull(enAsset, "Resources/Localization/en.json must exist");

            LocTable tr = JsonUtility.FromJson<LocTable>(trAsset.text);
            LocTable en = JsonUtility.FromJson<LocTable>(enAsset.text);
            Assert.IsNotNull(tr?.entries);
            Assert.IsNotNull(en?.entries);

            Dictionary<string, string> trMap = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> enMap = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (LocEntry e in tr.entries)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.key), "Empty TR key detected");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.value), $"Empty TR value for key '{e.key}'");
                trMap[e.key] = e.value;
            }
            foreach (LocEntry e in en.entries)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.key), "Empty EN key detected");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.value), $"Empty EN value for key '{e.key}'");
                enMap[e.key] = e.value;
            }

            foreach (string k in trMap.Keys)
            {
                Assert.IsTrue(enMap.ContainsKey(k), $"Key '{k}' exists in tr.json but is missing in en.json");
            }
            foreach (string k in enMap.Keys)
            {
                Assert.IsTrue(trMap.ContainsKey(k), $"Key '{k}' exists in en.json but is missing in tr.json");
            }

            Assert.IsTrue(trMap.ContainsKey("sports.tennis.title"), "sports.tennis.title must exist");
            Assert.IsTrue(trMap.ContainsKey("ui.menu.set_voice"), "ui.menu.set_voice must exist");
            Assert.IsTrue(trMap.ContainsKey("ui.menu.set_invert_y"), "ui.menu.set_invert_y must exist");
            Assert.IsTrue(trMap.ContainsKey("ui.menu.set_subtitles"), "ui.menu.set_subtitles must exist");
            Assert.IsTrue(trMap.ContainsKey("feedback.err.offline"), "feedback.err.offline must exist");
        }

        [Test]
        public void UpdateDecisionRuntime_EvaluatesMaintenanceForceSoftAndStoreUrl()
        {
            Assert.IsTrue(
                UpdateConfigKeys.DefaultIosStoreUrl.Contains("id6838324963"),
                "DefaultIosStoreUrl should point directly to Our World App Store ID 6838324963");

            try
            {
                // 1. Maintenance overrides everything
                UpdateDecisionRuntime.ApplyEntries(new Dictionary<string, string>
                {
                    { UpdateConfigKeys.MaintenanceAndroidEnabled, "true" },
                    { UpdateConfigKeys.MaintenanceIosEnabled, "true" },
                    { UpdateConfigKeys.MaintTitleEn, "Scheduled Maintenance" }
                });
                UpdateInfo maint = UpdateDecisionRuntime.BuildUpdateInfo(currentVersionCode: 99, languageCode: "en");
                Assert.IsNotNull(maint);
                Assert.IsTrue(maint.IsMaintenance);
                Assert.IsTrue(maint.ForceUpdate);
                Assert.AreEqual("Scheduled Maintenance", maint.Title);

                // 2. Force update when current < minRequired and force flag true
                UpdateDecisionRuntime.ApplyEntries(new Dictionary<string, string>
                {
                    { UpdateConfigKeys.AndroidLatest, "10" },
                    { UpdateConfigKeys.AndroidMin, "8" },
                    { UpdateConfigKeys.AndroidForce, "true" },
                    { UpdateConfigKeys.IosLatest, "10" },
                    { UpdateConfigKeys.IosMin, "8" },
                    { UpdateConfigKeys.IosForce, "true" }
                });
                UpdateInfo forced = UpdateDecisionRuntime.BuildUpdateInfo(currentVersionCode: 7, languageCode: "tr");
                Assert.IsNotNull(forced);
                Assert.IsFalse(forced.IsMaintenance);
                Assert.IsTrue(forced.ForceUpdate);
                Assert.IsNull(forced.CancelButtonText);

                // 3. Soft update when current >= minRequired but < latest
                UpdateInfo soft = UpdateDecisionRuntime.BuildUpdateInfo(currentVersionCode: 8, languageCode: "tr");
                Assert.IsNotNull(soft);
                Assert.IsFalse(soft.ForceUpdate);
                Assert.IsFalse(string.IsNullOrEmpty(soft.CancelButtonText));

                // 4. Up-to-date returns null
                UpdateInfo upToDate = UpdateDecisionRuntime.BuildUpdateInfo(currentVersionCode: 10, languageCode: "tr");
                Assert.IsNull(upToDate);
            }
            finally
            {
                UpdateDecisionRuntime.Clear();
            }
        }

        [Test]
        public void GraphicsAndMobileSettings_HaveUrpShadersAndZeroAccelerometerDrain()
        {
            Assert.IsNotNull(Shader.Find("Universal Render Pipeline/Lit"), "URP Lit shader must resolve");
            Assert.IsNotNull(Shader.Find("Universal Render Pipeline/Unlit"), "URP Unlit shader must resolve");
            Assert.IsNotNull(Shader.Find("Universal Render Pipeline/Simple Lit"), "URP Simple Lit shader must resolve");
            Assert.IsNotNull(Shader.Find("Universal Render Pipeline/Particles/Unlit"), "URP Particles/Unlit shader must resolve");
            Assert.AreEqual(0, PlayerSettings.accelerometerFrequency, "Unused accelerometer should stay disabled (0 Hz) to save mobile battery");
        }

        [Test]
        public void VoiceoverManifest_AllReferencedTurkishClipsExist()
        {
            TextAsset manifestAsset = Resources.Load<TextAsset>("Audio/Voice/tr/voice_manifest");
            Assert.IsNotNull(manifestAsset, "Resources/Audio/Voice/tr/voice_manifest.json must exist");

            VoiceManifestDoc doc = JsonUtility.FromJson<VoiceManifestDoc>(manifestAsset.text);
            Assert.IsNotNull(doc?.ambientEntries);
            Assert.Greater(doc.ambientEntries.Length, 20, "Voice manifest should contain ambient entries");

            string voiceDir = Path.Combine(Application.dataPath, "GRIDROAM/Resources/Audio/Voice/tr");
            HashSet<string> checkedIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (VoiceAmbientEntry entry in doc.ambientEntries)
            {
                string[] ids = { entry.clipId, entry.femaleClipId, entry.elderFemaleClipId, entry.maleClipId, entry.elderMaleClipId };
                foreach (string id in ids)
                {
                    if (string.IsNullOrEmpty(id) || !checkedIds.Add(id)) continue;
                    bool exists = File.Exists(Path.Combine(voiceDir, id + ".wav"))
                               || File.Exists(Path.Combine(voiceDir, id + ".ogg"))
                               || File.Exists(Path.Combine(voiceDir, id + ".mp3"));
                    Assert.IsTrue(exists, $"Voice clip '{id}' referenced in voice_manifest.json is missing on disk");
                }
            }
        }

        [Test]
        public void VoiceoverManifest_AllReferencedEnglishClipsExist_AndLicensesDocumented()
        {
            TextAsset manifestAsset = Resources.Load<TextAsset>("Audio/Voice/en/voice_manifest");
            Assert.IsNotNull(manifestAsset, "Resources/Audio/Voice/en/voice_manifest.json must exist");

            VoiceManifestDoc doc = JsonUtility.FromJson<VoiceManifestDoc>(manifestAsset.text);
            Assert.IsNotNull(doc?.ambientEntries);
            Assert.Greater(doc.ambientEntries.Length, 20, "English voice manifest should contain ambient entries");

            string voiceDir = Path.Combine(Application.dataPath, "GRIDROAM/Resources/Audio/Voice/en");
            HashSet<string> checkedIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (VoiceAmbientEntry entry in doc.ambientEntries)
            {
                string[] ids = { entry.clipId, entry.femaleClipId, entry.elderFemaleClipId, entry.maleClipId, entry.elderMaleClipId };
                foreach (string id in ids)
                {
                    if (string.IsNullOrEmpty(id) || !checkedIds.Add(id)) continue;
                    bool exists = File.Exists(Path.Combine(voiceDir, id + ".wav"))
                               || File.Exists(Path.Combine(voiceDir, id + ".ogg"))
                               || File.Exists(Path.Combine(voiceDir, id + ".mp3"));
                    Assert.IsTrue(exists, $"English voice clip '{id}' referenced in en/voice_manifest.json is missing on disk");
                }
            }

            // Spot-check critical English story & shooting range clips
            string[] mustExist = { "m01_dlg_1", "range_start_classic", "range_bullseye", "range_gold" };
            foreach (string id in mustExist)
            {
                Assert.IsTrue(File.Exists(Path.Combine(voiceDir, id + ".wav")), $"Expected English voice clip '{id}.wav'");
            }

            string licensePath = Path.Combine(Application.dataPath, "GRIDROAM/Resources/Audio/Voice/THIRD_PARTY_VOICE_LICENSES.txt");
            Assert.IsTrue(File.Exists(licensePath));
            string licText = File.ReadAllText(licensePath);
            Assert.IsTrue(licText.Contains("en_US-ljspeech-medium") && licText.Contains("Public Domain"),
                "THIRD_PARTY_VOICE_LICENSES.txt must document Public Domain / CC0 English models");
        }

        [Test]
        public void IosLaunchScreen_IsConfiguredInProjectSettings()
        {
            const string launchPath = "Assets/GRIDROAM/Art/UI/OurWorld_LaunchScreen.png";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(launchPath);
            Assert.IsNotNull(tex, "Branded iOS Launch Screen asset must exist at " + launchPath);

            UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            Assert.IsNotNull(psAssets);
            Assert.Greater(psAssets.Length, 0);

            SerializedObject so = new SerializedObject(psAssets[0]);
            Assert.AreEqual(1, so.FindProperty("iOSLaunchScreenType").intValue, "iPhone Launch Screen type should be Image & Background (1)");
            Assert.AreEqual(tex, so.FindProperty("iOSLaunchScreenLandscape").objectReferenceValue, "iPhone Landscape Launch Screen must reference OurWorld_LaunchScreen.png");
            Assert.AreEqual(1, so.FindProperty("iOSLaunchScreeniPadType").intValue, "iPad Launch Screen type should be Image & Background (1)");
            Assert.AreEqual(tex, so.FindProperty("iOSLaunchScreeniPadImage").objectReferenceValue, "iPad Launch Screen must reference OurWorld_LaunchScreen.png");
        }

        [Test]
        public void AccessibilityPreferences_InvertYAndSubtitles_PersistCleanly()
        {
            bool prevSub = GameHUDController.LargeSubtitles;
            int prevInv = PlayerPrefs.GetInt("ow_cam_invert_y", 0);
            try
            {
                GameObject tempGo = new GameObject("TempInputHubTest");
                try
                {
                    InputHub hub = tempGo.AddComponent<InputHub>();
                    hub.SetInvertY(true);
                    Assert.IsTrue(hub.InvertY);
                    Assert.AreEqual(1, PlayerPrefs.GetInt("ow_cam_invert_y", 0));

                    hub.SetInvertY(false);
                    Assert.IsFalse(hub.InvertY);
                    Assert.AreEqual(0, PlayerPrefs.GetInt("ow_cam_invert_y", 0));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tempGo);
                }

                GameObject hudGo = new GameObject("TempHudTest");
                try
                {
                    GameHUDController hud = hudGo.AddComponent<GameHUDController>();
                    hud.SetLargeSubtitles(true);
                    Assert.IsTrue(GameHUDController.LargeSubtitles);
                    hud.SetLargeSubtitles(false);
                    Assert.IsFalse(GameHUDController.LargeSubtitles);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(hudGo);
                }
            }
            finally
            {
                PlayerPrefs.SetInt("ow_cam_invert_y", prevInv);
                PlayerPrefs.SetInt("ow_subtitle_large", prevSub ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void PrivacyAndReleaseMetadata_AreConsistentAndValid()
        {
            string gradlePath = Path.Combine(Application.dataPath, "Plugins/Android/launcherTemplate.gradle");
            Assert.IsTrue(File.Exists(gradlePath));
            string gradle = File.ReadAllText(gradlePath);
            if (gradle.Contains("firebase-analytics"))
            {
                // Analytics is allowed only while the Gradle postprocessor strips AD_ID and disables ADID / ad personalization.
                string buildTools = File.ReadAllText(Path.Combine(Application.dataPath, "GRIDROAM/Scripts/Editor/OurWorldBuildTools.cs"));
                Assert.IsTrue(buildTools.Contains("google_analytics_adid_collection_enabled\", \"false\""),
                    "firebase-analytics requires OurWorldAndroidPostprocess to disable ADID collection");
                Assert.IsTrue(buildTools.Contains("google_analytics_default_allow_ad_personalization_signals\", \"false\""),
                    "firebase-analytics requires ad personalization signals to be disabled");
                Assert.IsTrue(buildTools.Contains("com.google.android.gms.permission.AD_ID"),
                    "firebase-analytics requires the AD_ID permission to be removed");
            }
            Assert.IsTrue(gradle.Contains("firebase-crashlytics-ndk"),
                "Android launcherTemplate.gradle should keep firebase-crashlytics-ndk");

            string xcprivacyPath = Path.Combine(Application.dataPath, "Plugins/iOS/PrivacyInfo.xcprivacy");
            Assert.IsTrue(File.Exists(xcprivacyPath));
            string plistXml = File.ReadAllText(xcprivacyPath);
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(plistXml);
            Assert.IsTrue(plistXml.Contains("NSPrivacyCollectedDataTypeCrashData"),
                "iOS PrivacyInfo.xcprivacy must declare Crash Data for Firebase Crashlytics");

            TextAsset highlightsAsset = Resources.Load<TextAsset>("ReleaseHighlights");
            Assert.IsNotNull(highlightsAsset, "Resources/ReleaseHighlights.json must exist");
            HighlightsDoc highlights = JsonUtility.FromJson<HighlightsDoc>(highlightsAsset.text);
            Assert.IsNotNull(highlights?.items);
            Assert.GreaterOrEqual(highlights.items.Length, 3);
            foreach (HighlightItem item in highlights.items)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.titleTr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.titleEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.descriptionTr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.descriptionEn));
                if (!string.IsNullOrWhiteSpace(item.version))
                {
                    Assert.AreEqual(highlights.version, item.version,
                        $"ReleaseHighlights.json item '{item.id}' belongs to version '{item.version}', expected current '{highlights.version}'");
                }
            }

            ReleaseHighlightsCatalog fullCatalog = JsonUtility.FromJson<ReleaseHighlightsCatalog>(highlightsAsset.text);
            List<ReleaseHighlightItem> filtered = ReleaseNotesService.FilterCurrentVersionItems(fullCatalog);
            Assert.AreEqual(highlights.items.Length, filtered.Count,
                "ReleaseHighlights.json should only contain items for the current release version");
        }

        [Test]
        public void ReleaseNotesService_FilterCurrentVersionItems_ExcludesOlderReleases()
        {
            ReleaseHighlightsCatalog catalog = new ReleaseHighlightsCatalog
            {
                version = "1.8.0",
                items = new List<ReleaseHighlightItem>
                {
                    new ReleaseHighlightItem { id = "a_v180", version = "1.8.0", titleTr = "Yeni" },
                    new ReleaseHighlightItem { id = "b_v180", titleTr = "Yeni Id" },
                    new ReleaseHighlightItem { id = "old_v170", version = "1.7.0", titleTr = "Eski" },
                    new ReleaseHighlightItem { id = "older_v160", titleTr = "Daha Eski" }
                }
            };

            List<ReleaseHighlightItem> filtered = ReleaseNotesService.FilterCurrentVersionItems(catalog);
            Assert.AreEqual(2, filtered.Count);
            Assert.AreEqual("a_v180", filtered[0].id);
            Assert.AreEqual("b_v180", filtered[1].id);
        }

        [Test]
        public void SaveData_RoundTripJsonSerialization_PreservesFields()
        {
            SaveData src = new SaveData
            {
                money = 777,
                energy = 64.5f,
                languageCode = "en",
                bestFishName = "Aynalı Sazan",
                footballWins = 3
            };
            src.completedMissionIds.Add("m01_get_the_keys");
            src.farmPlots.Add(new FarmPlotSaveEntry { plotId = "home_0", cropType = 2, growthProgress = 0.75f, isWatered = true });

            string json = JsonUtility.ToJson(src);
            SaveData dst = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(dst);
            Assert.AreEqual(777, dst.money);
            Assert.AreEqual(64.5f, dst.energy, 0.01f);
            Assert.AreEqual("en", dst.languageCode);
            Assert.AreEqual("Aynalı Sazan", dst.bestFishName);
            Assert.AreEqual(1, dst.completedMissionIds.Count);
            Assert.AreEqual(1, dst.farmPlots.Count);
            Assert.AreEqual("home_0", dst.farmPlots[0].plotId);
        }

        [Test]
        public void SultanbeyliGtaLoop_SaveQuotaAndPoliceConfig_AreValid()
        {
            Assert.IsTrue(OurWorld.World.PoliceWantedSystem.PoliceSystemEnabled, "Soft Wanted Traffic Patrol must be enabled");
            Assert.AreEqual(3, OurWorld.World.PoliceWantedSystem.MaxWantedStars, "Compact mobile Wanted Stars should be capped at 3");
            Assert.AreEqual(3, KuzeyyakaStoryChainController.ChainMissionIds.Length, "Sultanbeyli GTA chain must expose 3 missions");
            Assert.AreEqual(6, KuzeyyakaStoryChainController.AllStoryChainIds.Length, "Sultanbeyli extended realistic story chain must expose 6 missions (Act I + Act II)");
            Assert.AreEqual(4, OurWorld.Jobs.JobManager.MaxShiftsPerJobInWindow);
            Assert.AreEqual(1500, OurWorld.Jobs.JobManager.MaxSideJobCashInWindowTl);

            SaveData src = new SaveData
            {
                sultanbeyliChainInitialized = true,
                savedInFreeRoam = false,
                savedActiveMissionId = KuzeyyakaStoryChainController.Mission2Id,
                sideJobWindowStartPlaySec = 120f,
                sideJobWindowEarnedTl = 410,
                taxiShiftsInWindow = 2
            };
            string json = JsonUtility.ToJson(src);
            SaveData dst = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(dst);
            Assert.IsTrue(dst.sultanbeyliChainInitialized);
            Assert.IsFalse(dst.savedInFreeRoam);
            Assert.AreEqual(KuzeyyakaStoryChainController.Mission2Id, dst.savedActiveMissionId);
            Assert.AreEqual(410, dst.sideJobWindowEarnedTl);
            Assert.AreEqual(2, dst.taxiShiftsInWindow);
        }

        [Test]
        public void MainScene_HasCoreSystems_AndZeroMissingScripts()
        {
            Assert.Greater(EditorBuildSettings.scenes.Length, 0, "Build Settings must have at least one scene");
            EditorBuildSettingsScene primary = EditorBuildSettings.scenes[0];
            Assert.IsTrue(primary.enabled, "Primary scene must be enabled in Build Settings");
            Assert.IsTrue(File.Exists(primary.path), $"Primary scene missing at {primary.path}");

            Scene scene = EditorSceneManager.OpenScene(primary.path, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);

            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<SaveManager>(), "Main scene missing SaveManager");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<MissionManager>(), "Main scene missing MissionManager");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<PlayerModeController>(), "Main scene missing PlayerModeController");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<GameHUDController>(), "Main scene missing GameHUDController");
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<InputHub>(), "Main scene missing InputHub");

            int missingCount = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < all.Length; i++)
                {
                    missingCount += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(all[i].gameObject);
                }
            }
            Assert.AreEqual(0, missingCount, $"Main scene contains {missingCount} missing MonoBehaviour script references");
        }

        [Test]
        public void AssetOptimization_PropsAndVoiceover_MeetMobileSizeBudgets()
        {
            string[] decimatedProps =
            {
                "GRIDROAM/Art/Models/concrete_road_barrier/concrete_road_barrier_1k.fbx",
                "GRIDROAM/Art/Models/fire_hydrant/fire_hydrant_1k.fbx",
                "GRIDROAM/Art/Models/flood_lights/flood_lights_1k.fbx",
                "GRIDROAM/Art/Models/street_lamp_01/street_lamp_01_1k.fbx",
                "GRIDROAM/Art/Models/tool_cart/tool_cart_1k.fbx",
                "GRIDROAM/Art/Models/ocean_buoy/ocean_buoy_1k.fbx",
                "GRIDROAM/Art/Models/metal_trash_can/metal_trash_can_1k.fbx"
            };
            foreach (string rel in decimatedProps)
            {
                string full = Path.Combine(Application.dataPath, rel);
                Assert.IsTrue(File.Exists(full), $"Expected optimized prop FBX at {rel}");
                long bytes = new FileInfo(full).Length;
                Assert.Less(bytes, 650 * 1024, $"Prop {rel} grew above 650 KB budget ({bytes / 1024} KB)");
            }

            string voiceDir = Path.Combine(Application.dataPath, "GRIDROAM/Resources/Audio/Voice");
            string[] metas = Directory.GetFiles(voiceDir, "*.wav.meta", SearchOption.AllDirectories);
            Assert.Greater(metas.Length, 400, "Expected TR+EN voiceover .wav.meta files");
            int highQualityCount = 0;
            foreach (string m in metas)
            {
                string text = File.ReadAllText(m);
                if (!text.Contains("quality: 0.36")) highQualityCount++;
            }
            Assert.AreEqual(0, highQualityCount, $"{highQualityCount} voiceover clips are not set to 0.36 mobile Vorbis quality");
        }

        [Test]
        public void RuntimeScripts_HaveZeroSingleArgTurkishCustomPrompts()
        {
            string scriptsDir = Path.Combine(Application.dataPath, "GRIDROAM/Scripts");
            string[] files = Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories);
            var rxCall = new System.Text.RegularExpressions.Regex(@"SetCustomPrompt\s*\(([^;]+?)\);", System.Text.RegularExpressions.RegexOptions.Singleline);
            var rxStr = new System.Text.RegularExpressions.Regex(@"\$?""(?:[^""\\]|\\.)*""");
            var rxTr = new System.Text.RegularExpressions.Regex(@"[çğıöşüÇĞİÖŞÜ]");

            List<string> leaks = new List<string>();
            foreach (string f in files)
            {
                if (f.Replace('\\', '/').Contains("/Editor/")) continue;
                string txt = File.ReadAllText(f);
                foreach (System.Text.RegularExpressions.Match m in rxCall.Matches(txt))
                {
                    string args = m.Groups[1].Value;
                    if (args.Contains("?") || args.Contains("Tr(") || args.Contains("L(")) continue;
                    var strs = rxStr.Matches(args);
                    if (strs.Count == 1 && rxTr.IsMatch(strs[0].Value))
                    {
                        leaks.Add($"{Path.GetFileName(f)}: {strs[0].Value}");
                    }
                }
            }
            Assert.AreEqual(0, leaks.Count, "Single-argument Turkish SetCustomPrompt leaks found:\n" + string.Join("\n", leaks));
        }

        [Test]
        public void ExpandedGoogleMapsStreets_AndDoorwayClearance_AreValid()
        {
            EditorBuildSettingsScene primary = EditorBuildSettings.scenes[0];
            Scene scene = EditorSceneManager.OpenScene(primary.path, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);

            // 1. Verify both new Google Maps streets & smart citizens exist in the rebuilt scene
            Assert.IsNotNull(GameObject.Find("Street_09_HavadisSokagi"), "Street_09_HavadisSokagi must exist");
            Assert.IsNotNull(GameObject.Find("Street_10_KadifeSokagi"), "Street_10_KadifeSokagi must exist");
            Assert.IsNotNull(GameObject.Find("Road_HavadisSk"), "Road_HavadisSk must exist");
            Assert.IsNotNull(GameObject.Find("Road_KadifeSk"), "Road_KadifeSk must exist");
            Assert.IsNotNull(GameObject.Find("NPC_GultenTeyze_Havadis12"), "Havadis resident Gülten Teyze must exist");
            Assert.IsNotNull(GameObject.Find("NPC_IbrahimDede_Kadife24"), "Kadife resident İbrahim Dede must exist");

            // 2. Verify NO wardrobe/cabinet/bathroom/partition collider blocks the front doorway entry zone!
            (string houseName, float doorX, float zFront)[] enterableHouses =
            {
                ("Selman_No48_HeroHouse", -2.65f, 0.80f),
                ("Selman_No48_Backdrop_YellowApt", 0f, 4.9f),
                ("Selman_No48_Backdrop_ModernApt", 0f, 5.1f),
                ("Selman_No52_HalfBrickHouse", -2.8f, 0.80f),
                ("Selman_No54_CoralHouse", -2.4f, 1.00f),
                ("Selman_No66_YellowHouse", -0.75f, 0.40f),
                ("Selman_No81_RoseHouse", 0f, -0.40f),
                ("Selman_EastCorner_WhiteVilla", 0f, 1.20f),
                ("Selman_No46S_GreyPinkHouse", -1.6f, 0.80f),
                ("Selman_No50S_GardenHouse", -2.4f, 1.00f),
                ("Selman_GursuCorner_PeachHouse", 0f, 1.10f),
                ("Selman_GursuCorner_EastApt", 0f, 4.9f),
                ("Selman_CicekciCorner_WestApt", 0f, 5.1f),
                ("Selman_CicekciCorner_BrickHouse", -2.8f, 0.80f),
                ("Selman_No66S_CobaltDoor_HafsaTesisat", 0.55f, 0.80f),
                ("Selman_No81S_PowderBlueApt", 0f, 0.90f),
                ("Selman_SECorner_ConcreteHouse", -1.6f, 0.80f),
                ("Havadis_No12_YellowHouse", -0.75f, 0.40f),
                ("Havadis_No18_HalfBrickHouse", -2.8f, 0.80f),
                ("Havadis_No24_BlueApt", 0f, 0.90f),
                ("Kadife_No14_CoralHouse", -2.4f, 1.00f),
                ("Kadife_No24_RoseHouse", 0f, -0.40f),
                ("Kadife_No32_YellowApt", 0f, 4.9f)
            };

            List<string> blockedDoors = new List<string>();
            for (int i = 0; i < enterableHouses.Length; i++)
            {
                var h = enterableHouses[i];
                GameObject houseGo = GameObject.Find(h.houseName);
                Assert.IsNotNull(houseGo, $"Enterable house '{h.houseName}' must exist in scene");

                // Entry foyer box in world space: 1.2m wide around doorX, extending 1.6m inward from front wall
                Vector3 localEntryCenter = new Vector3(h.doorX, 1.0f, h.zFront - 0.95f);
                Vector3 worldEntryCenter = houseGo.transform.TransformPoint(localEntryCenter);
                Bounds entryCheck = new Bounds(worldEntryCenter, new Vector3(1.15f, 1.6f, 1.35f));

                BoxCollider[] childCols = houseGo.GetComponentsInChildren<BoxCollider>(includeInactive: false);
                for (int c = 0; c < childCols.Length; c++)
                {
                    BoxCollider bc = childCols[c];
                    if (bc == null || bc.isTrigger || bc.gameObject == houseGo) continue;
                    string n = bc.gameObject.name;
                    if (n.Contains("Lintel") || n.Contains("Kilim") || n.Contains("Floor")) continue;
                    if (bc.bounds.Intersects(entryCheck))
                    {
                        blockedDoors.Add($"{h.houseName} -> blocked by '{n}' (bounds={bc.bounds}, entry={entryCheck})");
                    }
                }
            }

            Assert.AreEqual(0, blockedDoors.Count,
                "Found furniture/walls blocking house doorways:\n" + string.Join("\n", blockedDoors));
        }

        [Test]
        public void FlagshipUiThemeApplier_StylesMainHudAndModals_WithoutErrors()
        {
            EditorBuildSettingsScene primary = EditorBuildSettings.scenes[0];
            Scene scene = EditorSceneManager.OpenScene(primary.path, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);

            GameHUDController hud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            Assert.IsNotNull(hud, "Main scene must contain GameHUDController");

            GameObject tempApplier = new GameObject("TempThemeApplierTest");
            try
            {
                OurWorldHudThemeApplier applier = tempApplier.AddComponent<OurWorldHudThemeApplier>();
                applier.ApplyFlagshipTheme();

                string[] cardNames = { "MissionBox", "DialoguePanel", "PhonePanel", "ShopCounterPanel", "PaintPalettePanel" };
                Transform[] all = hud.GetComponentsInChildren<Transform>(includeInactive: true);
                foreach (string cardName in cardNames)
                {
                    Transform found = null;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].name == cardName) { found = all[i]; break; }
                    }
                    Assert.IsNotNull(found, $"HUD element '{cardName}' must exist");
                    UnityEngine.UI.Image img = found.GetComponent<UnityEngine.UI.Image>();
                    Assert.IsNotNull(img);
                    Assert.AreEqual(OurWorldUiKit.CardSprite, img.sprite, $"'{cardName}' should use OurWorldUiKit.CardSprite");
                    Assert.IsNotNull(found.Find("HairlineBorder"), $"'{cardName}' should have HairlineBorder");
                    Assert.IsNotNull(found.Find("TopAccentGlow"), $"'{cardName}' should have TopAccentGlow");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempApplier);
            }
        }

        [Test]
        public void TacticalArena4v4_MapGraphSpawnsAndPoligonReplacement_AreValid()
        {
            // Verify old ShootingRangeInstaller no longer auto-bootstraps onto the world map
            var bootstrapMethod = typeof(OurWorld.World.ShootingRangeInstaller).GetMethod(
                "Bootstrap",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(bootstrapMethod);
            Assert.IsEmpty(
                bootstrapMethod.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false),
                "ShootingRangeInstaller.Bootstrap must not auto-spawn the old shooting range");

            // Verify 4v4 Tactical Arena spawns, elevated Site A ramps, 6-weapon CS catalog, bombsites, and connected 3-lane bot path graph
            Assert.AreEqual(6, OurWorld.World.TacticalWeaponCatalog.All.Length, "Tactical CS arsenal must expose 6 distinct weapons");
            Assert.AreEqual(4, OurWorld.World.TacticalArenaMap.BlueSpawns.Length, "Blue team must have 4 spawns (Player + 3 Ally Bots)");
            Assert.AreEqual(4, OurWorld.World.TacticalArenaMap.RedSpawns.Length, "Red team must have 4 spawns (4 Enemy Bots)");
            Assert.AreEqual("A", OurWorld.World.TacticalArenaMap.GetBombsiteAtLocal(OurWorld.World.TacticalArenaMap.SiteACenterLocal));
            Assert.AreEqual("B", OurWorld.World.TacticalArenaMap.GetBombsiteAtLocal(OurWorld.World.TacticalArenaMap.SiteBCenterLocal));
            Assert.IsNull(OurWorld.World.TacticalArenaMap.GetBombsiteAtLocal(Vector3.zero));
            Assert.AreEqual(OurWorld.World.TacticalArenaMap.SiteAHeight, OurWorld.World.TacticalArenaMap.SampleFloorLocalY(OurWorld.World.TacticalArenaMap.SiteACenterLocal), 0.01f);
            // Both ramps climb from the ground to the deck without a step, wherever the map scale puts them.
            float RampY(float z) => OurWorld.World.TacticalArenaMap.SampleFloorLocalY(new Vector3(-20f, 0f, z) * OurWorld.World.TacticalArenaMap.MapScale);
            foreach ((float foot, float top, string ramp) in new[] { (-1.5f, 4.5f, "south"), (19.5f, 13.5f, "north") })
            {
                Assert.AreEqual(0f, RampY(foot), 0.02f, $"Site A {ramp} ramp must start at ground level");
                float last = RampY(foot);
                for (int i = 1; i <= 20; i++)
                {
                    float y = RampY(Mathf.Lerp(foot, top, i / 20f));
                    Assert.Greater(y, last, $"Site A {ramp} ramp must keep rising");
                    Assert.Less(y - last, 0.12f, $"Site A {ramp} ramp must rise smoothly");
                    last = y;
                }
                Assert.AreEqual(OurWorld.World.TacticalArenaMap.SiteAHeight, last, 0.02f, $"Site A {ramp} ramp must reach the deck");
            }

            GameObject tempRoot = new GameObject("TempTacticalArenaTest");
            try
            {
                OurWorld.World.TacticalArenaMap.Build(tempRoot.transform);
                Assert.IsNotNull(OurWorld.World.TacticalArenaMap.Nodes);
                Assert.AreEqual(21, OurWorld.World.TacticalArenaMap.Nodes.Length, "3 lanes x 7 rows = 21 tactical navigation nodes");

                int blueNode = OurWorld.World.TacticalArenaMap.NearestNode(OurWorld.World.TacticalArenaMap.BlueSpawns[0]);
                int siteANode = OurWorld.World.TacticalArenaMap.NearestNode(OurWorld.World.TacticalArenaMap.SiteACenterLocal);
                int siteBNode = OurWorld.World.TacticalArenaMap.NearestNode(OurWorld.World.TacticalArenaMap.SiteBCenterLocal);
                int redNode = OurWorld.World.TacticalArenaMap.NearestNode(OurWorld.World.TacticalArenaMap.RedSpawns[0]);

                Assert.Greater(OurWorld.World.TacticalArenaMap.Path(blueNode, siteANode).Count, 0, "Bots must have a valid path from Blue Spawn to Site A");
                Assert.Greater(OurWorld.World.TacticalArenaMap.Path(blueNode, siteBNode).Count, 0, "Bots must have a valid path from Blue Spawn to Site B");
                Assert.Greater(OurWorld.World.TacticalArenaMap.Path(redNode, siteANode).Count, 0, "Red Bots must have a valid path to Site A for defuse");
                Assert.Greater(OurWorld.World.TacticalArenaMap.Path(redNode, siteBNode).Count, 0, "Red Bots must have a valid path to Site B for defuse");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }
        }

        [Test]
        public void OpenWorldExpansion5Pillars_CatalogsIconsAndPersistence_AreValid()
        {
            // 1. Every illustrated icon enum value generates a crisp non-null Sprite
            foreach (OurWorldIconId iconId in Enum.GetValues(typeof(OurWorldIconId)))
            {
                Sprite sp = OurWorldItemIcons.Get(iconId);
                Assert.IsNotNull(sp, $"Icon sprite for {iconId} must not be null");
                Assert.Greater(sp.rect.width, 32f, $"Icon sprite {iconId} must have valid width");
            }

            // 2. Pillar 1: Soft Wanted Patrol enabled + 4 working M5 Metro stations
            Assert.IsTrue(OurWorld.World.PoliceWantedSystem.PoliceSystemEnabled, "Soft Wanted Patrol system must be enabled");
            Assert.AreEqual(4, OurWorld.World.TransitAndDolmusManager.MetroStations.Length, "M5 Metro must have 4 active stations");

            // 3. Pillar 3: 3 Businesses + 3 Buyable Real Estate properties
            Assert.AreEqual(3, OurWorld.World.PlayerBusinessEmpireManager.Catalog.Length, "Player Business catalog must have 3 businesses");
            Assert.AreEqual(3, OurWorld.World.RealEstatePortfolioManager.Catalog.Length, "Real Estate portfolio must have 3 properties");

            // 4. Pillar 4: 6 persistent social contacts
            Assert.AreEqual(6, OurWorld.World.SocialContactsAndSquadManager.Contacts.Length, "Social contacts must have 6 neighbors");

            // 5. Pillar 5: 20/20 hidden memories (unique IDs + bilingual captions), 3 parkours, 8 photo quests
            Assert.AreEqual(20, OurWorld.World.NeighborhoodCollectibleManager.TotalCount, "Neighborhood memories must contain 20 hidden treasures");
            HashSet<string> memIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mem in OurWorld.World.NeighborhoodCollectibleManager.Memories)
            {
                Assert.IsTrue(memIds.Add(mem.Id), $"Duplicate memory ID: {mem.Id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(mem.CaptionTr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(mem.CaptionEn));
            }
            Assert.AreEqual(3, OurWorld.World.ParkourAndPhotoQuestManager.ParkourCourses.Length, "Must have 3 Parkour courses");
            Assert.AreEqual(8, OurWorld.World.ParkourAndPhotoQuestManager.PhotoQuests.Length, "Must have 8 Photo Quests");

            // 6. SaveData JSON round-trip persistence for all new expansion fields
            SaveData sample = new SaveData
            {
                dolmusPassengersCarried = 14,
                metroRidesCount = 3,
                nightRacesWon = 2,
                bestDriftScore = 4250f,
                boatRacesWon = 1,
                discoveredLakeIsland = true,
                hasAdoptedPet = true,
                petKind = "dog",
                petName = "Pati",
                petHasDoghouse = true,
                activeArenaAllyName = "Mert"
            };
            sample.ownedBusinessIds.Add("biz_cafe");
            sample.ownedPropertyIds.Add("prop_aydos_villa");
            sample.completedParkourIds.Add("pk_aydos_castle");
            sample.completedPhotoQuestIds.Add("photo_clocktower");

            string json = JsonUtility.ToJson(sample);
            SaveData restored = JsonUtility.FromJson<SaveData>(json);
            Assert.IsNotNull(restored);
            Assert.AreEqual(14, restored.dolmusPassengersCarried);
            Assert.AreEqual(4250f, restored.bestDriftScore, 0.01f);
            Assert.IsTrue(restored.discoveredLakeIsland);
            Assert.AreEqual("Pati", restored.petName);
            Assert.AreEqual("Mert", restored.activeArenaAllyName);
            Assert.IsTrue(restored.ownedBusinessIds.Contains("biz_cafe"));
            Assert.IsTrue(restored.ownedPropertyIds.Contains("prop_aydos_villa"));
            Assert.IsTrue(restored.completedParkourIds.Contains("pk_aydos_castle"));
            Assert.IsTrue(restored.completedPhotoQuestIds.Contains("photo_clocktower"));
        }

        [Test]
        public void PremiumCosmeticIap_CatalogAndPersistence_AreValid()
        {
            var defs = OurWorldIapCatalog.BuildProductDefinitions();
            Assert.AreEqual(3, OurWorldIapCatalog.All.Length, "Expected exactly 3 cosmetic/luxury packs");
            foreach (OurWorldIapProductSpec pack in OurWorldIapCatalog.All)
                Assert.AreEqual(UnityEngine.Purchasing.ProductType.NonConsumable, pack.Type, pack.ProductId + " must be a permanent purchase");
            Assert.AreEqual(5, OurWorldIapCatalog.DeveloperSupportTiers.Length, "Expected 5 developer support tiers");
            foreach (OurWorldIapProductSpec tier in OurWorldIapCatalog.DeveloperSupportTiers)
                Assert.Greater(OurWorldIapCatalog.GetDeveloperSupportTlAmount(tier.ProductId), 0, tier.ProductId + " needs an amount");
            Assert.AreEqual(OurWorldIapCatalog.SimulationSpecialItems.Length + OurWorldIapCatalog.PremiumOutfits.Length + OurWorldIapCatalog.MoneyPacks.Length + OurWorldIapCatalog.All.Length + OurWorldIapCatalog.DeveloperSupportTiers.Length + OurWorldIapCatalog.SimulationMicroIaps.Length,
                defs.Count, "Every catalog product must be registered with the store");
            HashSet<string> productIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < defs.Count; i++)
            {
                Assert.IsTrue(productIds.Add(defs[i].id), "Duplicate store product " + defs[i].id);
                OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(defs[i].id);
                Assert.IsNotNull(spec, defs[i].id);
                Assert.AreEqual(spec.Type, defs[i].type, defs[i].id + " registered with the wrong type");
                // A permanent product treated as consumable could not be restored; the reverse could be bought only once.
                Assert.AreEqual(defs[i].type == UnityEngine.Purchasing.ProductType.Consumable, OurWorldIapCatalog.IsConsumableProduct(defs[i].id), defs[i].id + " consumable flag disagrees with its type");
            }
            Assert.IsNotNull(OurWorldIapCatalog.Find(OurWorldIapCatalog.TacticalWeaponSkinsId));
            Assert.IsNotNull(OurWorldIapCatalog.Find(OurWorldIapCatalog.LuxuryGarageBoatId));
            Assert.IsNotNull(OurWorldIapCatalog.Find(OurWorldIapCatalog.VipPetAccessoriesId));
            Assert.AreEqual(5, OurWorld.World.TacticalWeaponCatalog.SkinNamesTr.Length);
            Assert.AreEqual(5, OurWorld.World.TacticalWeaponCatalog.SkinNamesEn.Length);

            SaveData sample = new SaveData
            {
                ownsIapTacticalWeaponSkins = true,
                equippedTacticalWeaponSkin = 2,
                ownsIapLuxuryGarageBoat = true,
                equippedVipCarFinish = 1,
                equipVipYachtTrim = true,
                ownsIapVipPetAccessories = true,
                equipVipPetCrown = true,
                equipVipPetCollarBowtie = true
            };
            sample.processedIapOrderIds.Add("tx_test_001");
            SaveData restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sample));
            Assert.IsTrue(restored.ownsIapTacticalWeaponSkins);
            Assert.AreEqual(2, restored.equippedTacticalWeaponSkin);
            Assert.IsTrue(restored.ownsIapLuxuryGarageBoat);
            Assert.AreEqual(1, restored.equippedVipCarFinish);
            Assert.IsTrue(restored.equipVipYachtTrim);
            Assert.IsTrue(restored.ownsIapVipPetAccessories);
            Assert.IsTrue(restored.processedIapOrderIds.Contains("tx_test_001"));
        }

        [Test]
        public void Volleyball_NormalDifficulty_MonteCarloBalanceAndDuration()
        {
            var diff = OurWorld.World.VolleyballDifficultyProfile.GetProfile(0);
            var rng = new System.Random(202604);
            const int matches = 400;
            int totalRallies = 0, totalShots = 0, totalAces = 0;
            int tealSoAtt = 0, tealSoWin = 0, burgSoAtt = 0, burgSoWin = 0;
            int tealPtsAll = 0, burgPtsAll = 0;
            double totalGameSeconds = 0.0;

            for (int m = 0; m < matches; m++)
            {
                int tSets = 0, bSets = 0, setNum = 1;
                while (!OurWorld.World.VolleyballRules.IsMatchWon(tSets, 3) && !OurWorld.World.VolleyballRules.IsMatchWon(bSets, 3))
                {
                    int ts = 0, bs = 0;
                    int serving = (setNum % 2 == 1) ? 0 : 1;
                    while (!OurWorld.World.VolleyballRules.IsSetWon(ts, bs, setNum, 3) && !OurWorld.World.VolleyballRules.IsSetWon(bs, ts, setNum, 3))
                    {
                        bool jumpServe = rng.NextDouble() < (serving == 0 ? 0.50 : diff.AiJumpServeRate);
                        float pServeFault = (serving == 0 && rng.NextDouble() < 0.50)
                            ? 0f
                            : diff.AiServeFaultRisk * (jumpServe ? 1.25f : 0.55f);
                        totalGameSeconds += 0.95;
                        int rally = 1;
                        int winner;
                        if (rng.NextDouble() < pServeFault)
                        {
                            winner = 1 - serving;
                        }
                        else
                        {
                            float pAce = OurWorld.World.VolleyballRules.ComputeServeAceChance(jumpServe ? 86f : 64f, defenderTimingQuality: 1);
                            if (rng.NextDouble() < pAce)
                            {
                                winner = serving;
                                totalAces++;
                            }
                            else
                            {
                                int turn = 1 - serving;
                                while (true)
                                {
                                    totalGameSeconds += 2.25;
                                    rally++;
                                    bool attackerIsReceiving = turn != serving;
                                    float pErr = OurWorld.World.VolleyballRules.ComputeAiAttackErrorChance(in diff, rally, attackerIsReceiving);
                                    if (rng.NextDouble() < pErr) { winner = 1 - turn; break; }

                                    OurWorld.World.VolleyballRules.ComputeBlockerRates(rally, attackerIsReceiving, out float stuffChance, out float roofRatio, out float softChance);
                                    float align = (rally <= 2 && attackerIsReceiving) ? 0.45f : 0.60f;
                                    if (rng.NextDouble() < align * stuffChance * roofRatio) { winner = 1 - turn; break; }
                                    if (rng.NextDouble() < align * softChance) { totalGameSeconds += 0.90; turn = 1 - turn; continue; }

                                    float pKill = OurWorld.World.VolleyballRules.ComputeAttackKillChance(
                                        rally, attackerIsReceiving, speedKmh: 78f, distRatio01: 0.45f, defenderTimingQuality: 1, isTip: false);
                                    if (rng.NextDouble() < pKill) { winner = turn; break; }
                                    turn = 1 - turn;
                                }
                            }
                        }
                        totalGameSeconds += 0.55;
                        totalRallies++;
                        totalShots += rally;
                        if (winner == 0) { ts++; tealPtsAll++; } else { bs++; burgPtsAll++; }
                        if (serving == 1) { tealSoAtt++; if (winner == 0) tealSoWin++; }
                        else { burgSoAtt++; if (winner == 1) burgSoWin++; }
                        if (winner != serving) serving = winner;
                    }
                    if (ts > bs) tSets++; else bSets++;
                    totalGameSeconds += 1.05;
                    setNum++;
                }
            }

            float avgRally = totalShots / (float)totalRallies;
            float tealSoPct = 100f * tealSoWin / tealSoAtt;
            float burgSoPct = 100f * burgSoWin / burgSoAtt;
            float acePct = 100f * totalAces / totalRallies;
            float tealSharePct = 100f * tealPtsAll / (tealPtsAll + burgPtsAll);
            double avgMatchSec6x = (totalGameSeconds / matches) / 6.0;

            Assert.That(avgRally, Is.InRange(3.0f, 8.0f), $"AvgRally={avgRally:F2}");
            Assert.That(tealSoPct, Is.InRange(45.0f, 70.0f), $"TealSideOut={tealSoPct:F1}%");
            Assert.That(burgSoPct, Is.InRange(45.0f, 70.0f), $"BurgundySideOut={burgSoPct:F1}%");
            Assert.That(acePct, Is.LessThanOrEqualTo(25.0f), $"Ace%={acePct:F1}%");
            Assert.That(tealSharePct, Is.GreaterThanOrEqualTo(35.0f), $"TealShare={tealSharePct:F1}%");
            Assert.That(avgMatchSec6x, Is.LessThan(175.0), $"AvgMatchSec@6x={avgMatchSec6x:F1}s");
        }
    }
}
