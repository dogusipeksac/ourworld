using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif
#if UNITY_EDITOR_OSX
using System.Diagnostics;
using UnityEditor.iOS.Xcode;
using Debug = UnityEngine.Debug;
#endif

namespace OurWorld.Editor
{
    /// <summary>
    /// Manual cross-platform build menu commands for GRIDROAM:
    /// - Android Test APK (Development + Profiler)
    /// - Android Google Play AAB (Release, IL2CPP ARM64)
    /// - iOS Xcode Project export (ready for USB iPhone testing & TestFlight Archive)
    /// Nothing runs automatically unless the developer explicitly clicks a menu command.
    /// </summary>
    public static class OurWorldBuildTools
    {
        private const string AndroidBuildDir = "Builds/Android";
        private const string IosBuildDir = "Builds/iOS/OurWorld_Xcode";

        [MenuItem("OurWorld/Build/0. Store Readiness Pre-Flight Check (v1.0.0)", priority = 19)]
        public static void RunStoreReadinessCheck()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            List<string> ok = new List<string>();
            List<string> warn = new List<string>();

            string androidId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            string iosId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            if (!string.IsNullOrEmpty(androidId) && androidId == iosId && !androidId.Contains("Default"))
                ok.Add($"Bundle ID: {androidId}");
            else
                warn.Add($"Bundle ID tutarsız: Android={androidId}, iOS={iosId}");

            if (!string.IsNullOrEmpty(PlayerSettings.companyName) && PlayerSettings.companyName != "DefaultCompany")
                ok.Add($"Şirket / Geliştirici: {PlayerSettings.companyName}");
            else
                warn.Add("companyName hâlâ 'DefaultCompany'!");

            ok.Add($"Sürüm: {PlayerSettings.bundleVersion} (Android VC={PlayerSettings.Android.bundleVersionCode}, iOS Build={PlayerSettings.iOS.buildNumber})");

            if (File.Exists(OurWorldPrototypeSetup.AppIconAssetPath))
                ok.Add("Uygulama İkonu (1024x1024 RGB PNG): Mevcut ve PlayerSettings'e atandı.");
            else
                warn.Add($"Uygulama İkonu eksik: {OurWorldPrototypeSetup.AppIconAssetPath}");

            if (File.Exists("Assets/Plugins/iOS/PrivacyInfo.xcprivacy"))
                ok.Add("iOS Privacy Manifest (PrivacyInfo.xcprivacy): Mevcut.");
            else
                warn.Add("iOS PrivacyInfo.xcprivacy eksik!");

            if (File.Exists("Docs/privacy_policy.html"))
                ok.Add("Gizlilik Politikası (Docs/privacy_policy.html): Mevcut.");
            else
                warn.Add("Gizlilik Politikası HTML dosyası eksik!");

            // Player feedback & mobile Firebase configs
            TextAsset fbConfig = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/GRIDROAM/Resources/FirebaseConfig.json");
            if (fbConfig != null && fbConfig.text.Contains("\"projectId\": \"\"") == false && fbConfig.text.Contains("\"apiKey\": \"\"") == false)
                ok.Add("Firebase öneri sistemi: FirebaseConfig.json dolu (ourworld-dd8dc).");
            else
                warn.Add("Firebase öneri sistemi yapılandırılmadı: Assets/GRIDROAM/Resources/FirebaseConfig.json (projectId + apiKey). Öneriler yalnızca cihazda bekler!");

            if (File.Exists("Assets/google-services.json"))
                ok.Add("Firebase Android config (Assets/google-services.json): Mevcut.");
            else
                warn.Add("Firebase Android config (Assets/google-services.json) eksik!");

            if (File.Exists("Assets/GoogleService-Info.plist"))
                ok.Add("Firebase iOS config (Assets/GoogleService-Info.plist): Mevcut.");
            else
                warn.Add("Firebase iOS config (Assets/GoogleService-Info.plist) eksik!");

            if (File.Exists("Assets/Plugins/Android/launcherTemplate.gradle") && File.Exists("Assets/Plugins/iOS/OurWorldCrashlytics.mm"))
                ok.Add("Firebase Crashlytics + Analytics (Android Gradle + iOS SPM/ObjC++ + C# köprüsü, ADID kapalı): Hazır.");
            else
                warn.Add("Firebase Crashlytics native köprü dosyaları eksik!");

            OurWorld.Core.Ads.AdMobConfig adCfg = OurWorld.Core.Ads.AdMobConfig.LoadFromResources();
            bool hasAdBridges = File.Exists("Assets/GRIDROAM/Native/Android/OurWorldAdMobBridge.java.txt")
                                && File.Exists("Assets/Plugins/iOS/OurWorldAdMob.mm");
            if (!hasAdBridges)
            {
                warn.Add("Google AdMob native köprü dosyaları eksik (OurWorldAdMobBridge.java.txt / OurWorldAdMob.mm)!");
            }
            else if (!adCfg.enabled)
            {
                ok.Add("Google AdMob Altyapısı (Android + iOS + UMP/ATT): Hazır, şu an pasif (enabled=false).");
            }
            else if (adCfg.useTestIds)
            {
                warn.Add("Google AdMob etkin ama useTestIds=true! Store yayını öncesi gerçek App ID / Unit ID girip useTestIds=false yap.");
            }
            else if (!adCfg.HasProductionAppId(false) || !adCfg.HasProductionAppId(true))
            {
                warn.Add("Google AdMob etkin ama Android veya iOS üretim App ID eksik (Resources/AdMobConfig.json).");
            }
            else
            {
                ok.Add("Google AdMob Altyapısı (Android + iOS + UMP/ATT): Üretim modunda hazır.");
            }

            if (File.Exists("firestore.rules"))
                ok.Add("Cloud Firestore güvenlik kuralları (firestore.rules): Mevcut.");
            else
                warn.Add("firestore.rules eksik!");

            if (File.Exists("remote_config.json") && File.Exists("Assets/GRIDROAM/Resources/OurWorldBuildInfo.txt"))
                ok.Add("Force / Soft Update & Bakım (Firebase Remote Config + OurWorldBuildInfo): Hazır.");
            else
                warn.Add("Force / Soft Update (remote_config.json / OurWorldBuildInfo.txt) eksik!");

            // Mission catalog size (store v1 = 10 missions)
            OurWorld.Missions.MissionCatalog catalog = AssetDatabase.LoadAssetAtPath<OurWorld.Missions.MissionCatalog>("Assets/GRIDROAM/Data/Missions/MissionCatalog.asset");
            if (catalog != null && catalog.missions.Count >= 10)
                ok.Add($"Görev kataloğu: {catalog.missions.Count} görev.");
            else
                warn.Add($"Görev kataloğu eksik: {(catalog != null ? catalog.missions.Count : 0)}/10 (OurWorld > Görevler > Bölüm 2 Görevlerini Oluştur).");

            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 1 && scenes[0] == OurWorldPrototypeSetup.TestScenePath)
                ok.Add($"Giriş Sahnesi: {scenes[0]} (SampleScene devre dışı).");
            else
                warn.Add($"Build Settings sahnelerini kontrol et (etkin sayı: {scenes.Length}).");

            if (PlayerSettings.Android.useCustomKeystore)
                ok.Add("Android Release Keystore: Etkin.");
            else
                warn.Add("Android Release Keystore henüz seçilmedi (Google Play AAB yüklemesi için Publishing Settings'ten keystore oluştur/seç).");

            string summary = "=== OURWORLD (v1.0.0) STORE HAZIRLIK RAPORU ===\n\n" +
                             "HAZIR (" + ok.Count + "):\n- " + string.Join("\n- ", ok) +
                             (warn.Count > 0 ? "\n\nDİKKAT / EKSİK (" + warn.Count + "):\n- " + string.Join("\n- ", warn) : "\n\nTüm otomatik kontroller geçti!");
            Debug.Log(summary);
            EditorUtility.DisplayDialog("OurWorld — Store Readiness", summary, "Tamam");
        }

        [MenuItem("OurWorld/Build/Apply Branded iOS Launch Screen")]
        public static void ApplyIosLaunchScreenSettings()
        {
            const string launchPath = "Assets/GRIDROAM/Art/UI/OurWorld_LaunchScreen.png";
            AssetDatabase.ImportAsset(launchPath, ImportAssetOptions.ForceUpdate);

            TextureImporter ti = AssetImporter.GetAtPath(launchPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }

            Texture2D launchTex = AssetDatabase.LoadAssetAtPath<Texture2D>(launchPath);
            if (launchTex == null)
            {
                Debug.LogError($"[OurWorldBuildTools] Launch screen texture missing at {launchPath}");
                return;
            }

            UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAssets == null || psAssets.Length == 0)
            {
                Debug.LogError("[OurWorldBuildTools] Could not load ProjectSettings.asset");
                return;
            }

            SerializedObject so = new SerializedObject(psAssets[0]);
            Color bg = new Color(15f / 255f, 20f / 255f, 25f / 255f, 1f); // #0F1419

            void SetInt(string prop, int val)
            {
                SerializedProperty p = so.FindProperty(prop);
                if (p != null) p.intValue = val;
            }
            void SetFloat(string prop, float val)
            {
                SerializedProperty p = so.FindProperty(prop);
                if (p != null) p.floatValue = val;
            }
            void SetObj(string prop, UnityEngine.Object val)
            {
                SerializedProperty p = so.FindProperty(prop);
                if (p != null) p.objectReferenceValue = val;
            }
            void SetCol(string prop, Color val)
            {
                SerializedProperty p = so.FindProperty(prop);
                if (p != null) p.colorValue = val;
            }

            // 1 = Image and Background (Relative Size) — scales cleanly across all iPhone & iPad landscape ratios
            SetInt("iOSLaunchScreenType", 1);
            SetObj("iOSLaunchScreenLandscape", launchTex);
            SetCol("iOSLaunchScreenBackgroundColor", bg);
            SetFloat("iOSLaunchScreenFillPct", 100f);

            SetInt("iOSLaunchScreeniPadType", 1);
            SetObj("iOSLaunchScreeniPadImage", launchTex);
            SetCol("iOSLaunchScreeniPadBackgroundColor", bg);
            SetFloat("iOSLaunchScreeniPadFillPct", 100f);

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[OurWorldBuildTools] Applied branded iOS Launch Screen (iPhone Landscape + iPad) to ProjectSettings.");
        }

        [MenuItem("OurWorld/Build/Android - Build Test APK (Development)", priority = 20)]
        public static void BuildAndroidTestApk()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Our World Build", "Etkin sahne bulunamadı. Önce 'OurWorld -> 1. Build Sultanbeyli Selman Sokağı (Görevler 1-5 + Yan İşler)' komutunu çalıştır.", "Tamam");
                return;
            }

            Directory.CreateDirectory(AndroidBuildDir);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            string outputPath = Path.Combine(AndroidBuildDir, "OurWorld_Test.apk");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.AllowDebugging
            };

            ExecuteBuild(options, "Android Test APK");
        }

        [MenuItem("OurWorld/Build/Android - Build Google Play AAB (Release)", priority = 21)]
        public static void BuildAndroidPlayAab()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Our World Build", "Etkin sahne bulunamadı. Önce 'OurWorld -> 1. Build Sultanbeyli Selman Sokağı (Görevler 1-5 + Yan İşler)' komutunu çalıştır.", "Tamam");
                return;
            }

            if (!PlayerSettings.Android.useCustomKeystore)
            {
                bool proceed = EditorUtility.DisplayDialog(
                    "Google Play Signing Notice",
                    "Custom Android Keystore is not enabled in Player Settings -> Publishing Settings.\n\nGoogle Play requires a release upload keystore for AAB submission. Continue with unsigned/debug AAB export anyway?",
                    "Continue",
                    "Cancel");
                if (!proceed) return;
            }

            Directory.CreateDirectory(AndroidBuildDir);
            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            string outputPath = Path.Combine(AndroidBuildDir, "OurWorld_GooglePlay.aab");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "Android Google Play AAB");
        }

        public static void BuildAndroidPlayAabBatchmode()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError("[OurWorld Build] No enabled scenes found for Android AAB build.");
                EditorApplication.Exit(1);
                return;
            }

            string ksPath = System.Environment.GetEnvironmentVariable("OURWORLD_ANDROID_KEYSTORE");
            string ksPass = System.Environment.GetEnvironmentVariable("OURWORLD_ANDROID_STOREPASS");
            string keyAlias = System.Environment.GetEnvironmentVariable("OURWORLD_ANDROID_ALIAS");
            string keyPass = System.Environment.GetEnvironmentVariable("OURWORLD_ANDROID_KEYPASS");
            string androidVersionNameOverride = System.Environment.GetEnvironmentVariable("OURWORLD_ANDROID_VERSION_NAME");
            string prevBundleVersion = PlayerSettings.bundleVersion;

            if (!string.IsNullOrWhiteSpace(androidVersionNameOverride))
            {
                PlayerSettings.bundleVersion = androidVersionNameOverride.Trim();
                Debug.Log($"[OurWorld Build] Android versionName override: {PlayerSettings.bundleVersion} (versionCode={PlayerSettings.Android.bundleVersionCode})");
            }

            bool prevUseCustom = PlayerSettings.Android.useCustomKeystore;
            string prevKsName = PlayerSettings.Android.keystoreName;
            string prevAlias = PlayerSettings.Android.keyaliasName;

            if (!string.IsNullOrEmpty(ksPath) && File.Exists(ksPath) && !string.IsNullOrEmpty(ksPass) && !string.IsNullOrEmpty(keyAlias))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = keyAlias;
                PlayerSettings.Android.keyaliasPass = !string.IsNullOrEmpty(keyPass) ? keyPass : ksPass;
                Debug.Log($"[OurWorld Build] Android upload keystore configured: {ksPath} (alias: {keyAlias})");
            }
            else
            {
                Debug.LogWarning("[OurWorld Build] OURWORLD_ANDROID_KEYSTORE env vars not set; building unsigned/debug-signed AAB.");
            }

            Directory.CreateDirectory(AndroidBuildDir);
            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            string outputPath = Path.Combine(AndroidBuildDir, "OurWorld_GooglePlay.aab");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            // Keep secrets and temporary Android versionName overrides out of ProjectSettings.asset after headless build
            PlayerSettings.bundleVersion = prevBundleVersion;
            PlayerSettings.Android.keystorePass = string.Empty;
            PlayerSettings.Android.keyaliasPass = string.Empty;
            PlayerSettings.Android.useCustomKeystore = prevUseCustom;
            PlayerSettings.Android.keystoreName = prevKsName;
            PlayerSettings.Android.keyaliasName = prevAlias;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[OurWorld Build] Android Google Play AAB succeeded: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB)");
            }
            else
            {
                Debug.LogError($"[OurWorld Build] Android Google Play AAB finished with result: {summary.result} (errors={summary.totalErrors})");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("OurWorld/Build/iOS - Export Xcode Project", priority = 22)]
        public static void ExportIosXcodeProject()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Our World Build", "Etkin sahne bulunamadı. Önce 'OurWorld -> 1. Build Sultanbeyli Selman Sokağı (Görevler 1-5 + Yan İşler)' komutunu çalıştır.", "Tamam");
                return;
            }

            Directory.CreateDirectory(IosBuildDir);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = IosBuildDir,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "iOS Xcode Project");
        }

        public static void ExportIosXcodeProjectBatchmode()
        {
            OurWorldPrototypeSetup.ConfigureCrossPlatformMobileSettings();
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError("[OurWorld Build] No enabled scenes found for iOS Xcode export.");
                EditorApplication.Exit(1);
                return;
            }

            Directory.CreateDirectory(IosBuildDir);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = IosBuildDir,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[OurWorld Build] iOS Xcode Project succeeded: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB)");
            }
            else
            {
                Debug.LogError($"[OurWorld Build] iOS Xcode Project finished with result: {summary.result} (errors={summary.totalErrors})");
                EditorApplication.Exit(1);
            }
        }

        private static string[] GetEnabledScenes()
        {
            List<string> enabled = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s != null && s.enabled && !string.IsNullOrEmpty(s.path) && s.path != "Assets/Scenes/SampleScene.unity")
                {
                    enabled.Add(s.path);
                }
            }

            if (enabled.Count == 0 && File.Exists(OurWorldPrototypeSetup.TestScenePath))
            {
                enabled.Add(OurWorldPrototypeSetup.TestScenePath);
            }

            return enabled.ToArray();
        }

        private static void ExecuteBuild(BuildPlayerOptions options, string label)
        {
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[OurWorld Build] {label} succeeded: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB)");
            }
            else
            {
                Debug.LogError($"[OurWorld Build] {label} finished with result: {summary.result}");
            }
        }
    }

#if UNITY_ANDROID
    /// <summary>
    /// Automatically copies Assets/google-services.json into the exported Android Gradle launcher module
    /// so Firebase Google Services & Crashlytics NDK plugins link cleanly on every APK/AAB build.
    /// </summary>
    public class OurWorldAndroidPostprocess : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string src = Path.GetFullPath("Assets/google-services.json");
            if (!File.Exists(src))
            {
                Debug.LogWarning("[OurWorld Android Postprocess] Assets/google-services.json not found — Firebase Crashlytics will be skipped.");
                return;
            }

            DirectoryInfo parent = Directory.GetParent(unityLibraryPath);
            if (parent == null) return;

            string launcherDir = Path.Combine(parent.FullName, "launcher");
            if (Directory.Exists(launcherDir))
            {
                string dst = Path.Combine(launcherDir, "google-services.json");
                File.Copy(src, dst, overwrite: true);
                Debug.Log($"[OurWorld Android Postprocess] Copied google-services.json -> {dst}");
            }

            string manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            OurWorld.Core.Ads.AdMobConfig adCfg = LoadAdMobConfigFromDisk();
            if (adCfg != null && adCfg.enabled)
            {
                ConfigureAndroidAdMob(unityLibraryPath, manifestPath, adCfg);
            }
            else
            {
                DisableAnalyticsAdId(manifestPath);
            }
        }

        private const string AndroidPlayServicesAdsDep = "com.google.android.gms:play-services-ads:25.6.0";
        private const string AndroidUmpDep = "com.google.android.ump:user-messaging-platform:4.0.0";

        private static OurWorld.Core.Ads.AdMobConfig LoadAdMobConfigFromDisk()
        {
            string cfgPath = Path.GetFullPath("Assets/GRIDROAM/Resources/AdMobConfig.json");
            if (!File.Exists(cfgPath)) return null;
            try
            {
                return JsonUtility.FromJson<OurWorld.Core.Ads.AdMobConfig>(File.ReadAllText(cfgPath));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OurWorld Android Postprocess] Failed reading AdMobConfig.json: {ex.Message}");
                return null;
            }
        }

        private static void ConfigureAndroidAdMob(string unityLibraryPath, string manifestPath, OurWorld.Core.Ads.AdMobConfig adCfg)
        {
            // 1. Copy native Java AdMob + UMP bridge into unityLibrary Java sources
            string bridgeSrc = Path.GetFullPath("Assets/GRIDROAM/Native/Android/OurWorldAdMobBridge.java.txt");
            if (File.Exists(bridgeSrc))
            {
                string bridgeDstDir = Path.Combine(unityLibraryPath, "src", "main", "java", "com", "dogusipeksac", "ourworld", "ads");
                Directory.CreateDirectory(bridgeDstDir);
                string bridgeDst = Path.Combine(bridgeDstDir, "OurWorldAdMobBridge.java");
                File.Copy(bridgeSrc, bridgeDst, overwrite: true);
                Debug.Log($"[OurWorld Android Postprocess] Injected OurWorldAdMobBridge.java -> {bridgeDst}");
            }
            else
            {
                Debug.LogWarning("[OurWorld Android Postprocess] Assets/GRIDROAM/Native/Android/OurWorldAdMobBridge.java.txt missing!");
            }

            // 2. Inject Google Mobile Ads + UMP Gradle dependencies into unityLibrary/build.gradle
            string gradlePath = Path.Combine(unityLibraryPath, "build.gradle");
            if (File.Exists(gradlePath))
            {
                string gradle = File.ReadAllText(gradlePath);
                bool modified = false;
                if (!gradle.Contains("play-services-ads"))
                {
                    gradle = gradle.Replace("dependencies {",
                        "dependencies {\n    implementation '" + AndroidPlayServicesAdsDep + "'\n    implementation '" + AndroidUmpDep + "'");
                    modified = true;
                }
                if (modified)
                {
                    File.WriteAllText(gradlePath, gradle);
                    Debug.Log($"[OurWorld Android Postprocess] Added {AndroidPlayServicesAdsDep} & {AndroidUmpDep} to unityLibrary/build.gradle.");
                }
            }

            // 3. Inject AdMob APPLICATION_ID, ANR-prevention optimization flags, and AD_ID permission into AndroidManifest.xml
            if (!File.Exists(manifestPath)) return;
            const string androidNs = "http://schemas.android.com/apk/res/android";
            System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
            doc.Load(manifestPath);
            System.Xml.XmlElement manifest = doc.DocumentElement;
            if (manifest == null) return;

            bool hasAdId = false;
            foreach (System.Xml.XmlNode n in manifest.SelectNodes("uses-permission"))
            {
                if (n is System.Xml.XmlElement e && e.GetAttribute("name", androidNs) == "com.google.android.gms.permission.AD_ID")
                {
                    e.RemoveAttribute("node", "http://schemas.android.com/tools");
                    hasAdId = true;
                }
            }
            if (!hasAdId)
            {
                System.Xml.XmlElement perm = doc.CreateElement("uses-permission");
                perm.SetAttribute("name", androidNs, "com.google.android.gms.permission.AD_ID");
                manifest.AppendChild(perm);
            }

            System.Xml.XmlElement app = manifest.SelectSingleNode("application") as System.Xml.XmlElement;
            if (app != null)
            {
                string appId = adCfg.ResolveAppId(RuntimePlatform.Android);
                SetOrAddMeta(doc, app, androidNs, "com.google.android.gms.ads.APPLICATION_ID", appId);
                SetOrAddMeta(doc, app, androidNs, "com.google.android.gms.ads.flag.OPTIMIZE_INITIALIZATION", "true");
                SetOrAddMeta(doc, app, androidNs, "com.google.android.gms.ads.flag.OPTIMIZE_AD_LOADING", "true");
            }
            doc.Save(manifestPath);
            Debug.Log($"[OurWorld Android Postprocess] Configured Google AdMob (useTestIds={adCfg.useTestIds}, appId={adCfg.ResolveAppId(RuntimePlatform.Android)}).");
        }

        private static void SetOrAddMeta(System.Xml.XmlDocument doc, System.Xml.XmlElement app, string androidNs, string name, string value)
        {
            foreach (System.Xml.XmlNode n in app.SelectNodes("meta-data"))
            {
                if (n is System.Xml.XmlElement e && e.GetAttribute("name", androidNs) == name)
                {
                    e.SetAttribute("value", androidNs, value);
                    return;
                }
            }
            System.Xml.XmlElement meta = doc.CreateElement("meta-data");
            meta.SetAttribute("name", androidNs, name);
            meta.SetAttribute("value", androidNs, value);
            app.AppendChild(meta);
        }

        /// <summary>
        /// Firebase Analytics without Advertising ID: removes the AD_ID permission merged in by play-services-measurement
        /// and turns off ADID collection / ad personalization signals.
        /// </summary>
        private static void DisableAnalyticsAdId(string manifestPath)
        {
            if (!File.Exists(manifestPath)) return;
            const string androidNs = "http://schemas.android.com/apk/res/android";
            const string toolsNs = "http://schemas.android.com/tools";
            System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
            doc.Load(manifestPath);
            System.Xml.XmlElement manifest = doc.DocumentElement;
            if (manifest == null) return;
            if (!manifest.HasAttribute("xmlns:tools")) manifest.SetAttribute("xmlns:tools", toolsNs);

            bool hasPerm = false;
            foreach (System.Xml.XmlNode n in manifest.SelectNodes("uses-permission"))
            {
                if (n is System.Xml.XmlElement e && e.GetAttribute("name", androidNs) == "com.google.android.gms.permission.AD_ID") hasPerm = true;
            }
            if (!hasPerm)
            {
                System.Xml.XmlElement perm = doc.CreateElement("uses-permission");
                perm.SetAttribute("name", androidNs, "com.google.android.gms.permission.AD_ID");
                perm.SetAttribute("node", toolsNs, "remove");
                manifest.AppendChild(perm);
            }

            System.Xml.XmlElement app = manifest.SelectSingleNode("application") as System.Xml.XmlElement;
            if (app != null)
            {
                AddMeta(doc, app, androidNs, "google_analytics_adid_collection_enabled", "false");
                AddMeta(doc, app, androidNs, "google_analytics_default_allow_ad_personalization_signals", "false");
            }
            doc.Save(manifestPath);
            Debug.Log("[OurWorld Android Postprocess] Firebase Analytics: AD_ID permission removed, ADID collection disabled.");
        }

        private static void AddMeta(System.Xml.XmlDocument doc, System.Xml.XmlElement app, string androidNs, string name, string value)
        {
            foreach (System.Xml.XmlNode n in app.SelectNodes("meta-data"))
            {
                if (n is System.Xml.XmlElement e && e.GetAttribute("name", androidNs) == name) return;
            }
            System.Xml.XmlElement meta = doc.CreateElement("meta-data");
            meta.SetAttribute("name", androidNs, name);
            meta.SetAttribute("value", androidNs, value);
            app.AppendChild(meta);
        }
    }
#endif

#if UNITY_EDITOR_OSX
    /// <summary>
    /// Automatically configures exported iOS Xcode Info.plist, GoogleService-Info.plist,
    /// Firebase SPM dependencies (FirebaseCore, FirebaseCrashlytics, FirebaseAnalytics — ADID collection disabled),
    /// -ObjC linker flags, DWARF with dSYM, and the Crashlytics dSYM upload Run Script phase.
    /// </summary>
    public class OurWorldIosPostprocess : IPostprocessBuildWithReport
    {
        private const string FirebaseIosSdkUrl = "https://github.com/firebase/firebase-ios-sdk";
        private const string FirebaseIosSdkVersion = "13.2.0";
        private const string GoogleMobileAdsIosSpmUrl = "https://github.com/googleads/swift-package-manager-google-mobile-ads.git";
        private const string GoogleMobileAdsIosSpmVersion = "13.13.0";

        // Official Google Mobile Ads SKAdNetwork identifiers for iOS attribution.
        private static readonly string[] GoogleSkAdNetworkIds =
        {
            "cstr6suwn9.skadnetwork", "4fzdc2evr5.skadnetwork", "2fnua5tdw4.skadnetwork", "ydx93a7ass.skadnetwork",
            "p78axxw29g.skadnetwork", "v72qych5uu.skadnetwork", "ludvb6z3bs.skadnetwork", "cp8zw746q7.skadnetwork",
            "3sh42y64q3.skadnetwork", "c6k4g5qg8m.skadnetwork", "s39g8k73mm.skadnetwork", "3qy4746246.skadnetwork",
            "f38h382jlk.skadnetwork", "hs6bdukanm.skadnetwork", "mlmmfzh3r3.skadnetwork", "v4nxqhlyqp.skadnetwork",
            "wzmmz9fp6w.skadnetwork", "su67r6k2v3.skadnetwork", "yclnxrl5pm.skadnetwork", "t38b2kh725.skadnetwork",
            "7ug5zh24hu.skadnetwork", "gta9lk7p23.skadnetwork", "vutu7akeur.skadnetwork", "y5ghdn5j9k.skadnetwork",
            "v9wttpbfk9.skadnetwork", "n38lu8286q.skadnetwork", "47vhws6wlr.skadnetwork", "kbd757ywx3.skadnetwork",
            "9t245vhmpl.skadnetwork", "a2p9lx4jpn.skadnetwork", "22mmun2rn5.skadnetwork", "44jx6755aq.skadnetwork",
            "k674qkevps.skadnetwork", "4468km3ulz.skadnetwork", "2u9pt9hc89.skadnetwork", "8s468mfl3y.skadnetwork",
            "klf5c3l5u5.skadnetwork", "ppxm28t8ap.skadnetwork", "kbmxgpxpgc.skadnetwork", "uw77j35x4d.skadnetwork",
            "578prtvx9j.skadnetwork", "4dzt52r2t5.skadnetwork", "tl55sbb4fm.skadnetwork", "c3frkrj4fj.skadnetwork",
            "e5fvkxwrpn.skadnetwork", "8c4e2ghe7u.skadnetwork", "3rd42ekr43.skadnetwork", "97r2b46745.skadnetwork",
            "3qcr597p9d.skadnetwork"
        };

        private static OurWorld.Core.Ads.AdMobConfig LoadIosAdMobConfigFromDisk()
        {
            string cfgPath = Path.GetFullPath("Assets/GRIDROAM/Resources/AdMobConfig.json");
            if (!File.Exists(cfgPath)) return null;
            try
            {
                return JsonUtility.FromJson<OurWorld.Core.Ads.AdMobConfig>(File.ReadAllText(cfgPath));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OurWorld iOS Postprocess] Failed reading AdMobConfig.json: {ex.Message}");
                return null;
            }
        }

        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            string plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath))
            {
                return;
            }

            PlistDocument plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            PlistElementDict root = plist.root;

            // Avoid repeated manual export compliance prompts on TestFlight / App Store uploads.
            root.SetString("CFBundleDisplayName", "Our World");
            root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            root.SetBoolean("UIRequiresFullScreen", true);

            OurWorld.Core.Ads.AdMobConfig adCfg = LoadIosAdMobConfigFromDisk();
            bool adsEnabled = adCfg != null && adCfg.enabled;
            if (adsEnabled)
            {
                root.SetString("GADApplicationIdentifier", adCfg.ResolveAppId(RuntimePlatform.IPhonePlayer));
                string attText = !string.IsNullOrWhiteSpace(adCfg.attDescriptionTr)
                    ? adCfg.attDescriptionTr
                    : (!string.IsNullOrWhiteSpace(adCfg.attDescriptionEn)
                        ? adCfg.attDescriptionEn
                        : "This identifier will be used to deliver personalized ads to you.");
                root.SetString("NSUserTrackingUsageDescription", attText);
                AddSkAdNetworkItems(root, GoogleSkAdNetworkIds);
            }
            else
            {
                // Firebase Analytics without IDFA / ad personalization (no ATT prompt needed, NSPrivacyTracking stays false)
                root.SetBoolean("GOOGLE_ANALYTICS_ADID_COLLECTION_ENABLED", false);
                root.SetBoolean("GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS", false);
            }

            plist.WriteToFile(plistPath);

            // Copy GoogleService-Info.plist into exported Xcode project
            string firebasePlistSrc = Path.GetFullPath("Assets/GoogleService-Info.plist");
            string firebasePlistDst = Path.Combine(report.summary.outputPath, "GoogleService-Info.plist");
            bool hasFirebasePlist = File.Exists(firebasePlistSrc);
            if (hasFirebasePlist)
            {
                File.Copy(firebasePlistSrc, firebasePlistDst, overwrite: true);
            }

            string pbxPath = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (File.Exists(pbxPath))
            {
                PBXProject pbx = new PBXProject();
                pbx.ReadFromFile(pbxPath);
                string mainTarget = pbx.GetUnityMainTargetGuid();
                string frameworkTarget = pbx.GetUnityFrameworkTargetGuid();

                if (hasFirebasePlist)
                {
                    string fileGuid = pbx.AddFile("GoogleService-Info.plist", "GoogleService-Info.plist", PBXSourceTree.Source);
                    pbx.AddFileToBuild(mainTarget, fileGuid);
                }

                // Mandatory Firebase static framework linker flag (-ObjC) & dSYM generation for Crashlytics
                pbx.AddBuildProperty(mainTarget, "OTHER_LDFLAGS", "-ObjC");
                pbx.AddBuildProperty(frameworkTarget, "OTHER_LDFLAGS", "-ObjC");
                // The Firebase bridges use @try, which Unity's export switches off.
                pbx.SetBuildProperty(mainTarget, "GCC_ENABLE_OBJC_EXCEPTIONS", "YES");
                pbx.SetBuildProperty(frameworkTarget, "GCC_ENABLE_OBJC_EXCEPTIONS", "YES");
                pbx.SetBuildProperty(mainTarget, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");
                pbx.SetBuildProperty(frameworkTarget, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");

                if (adsEnabled)
                {
                    pbx.AddFrameworkToProject(mainTarget, "AppTrackingTransparency.framework", true);
                    pbx.AddFrameworkToProject(frameworkTarget, "AppTrackingTransparency.framework", true);
                }

                // Official Firebase Crashlytics dSYM upload Run Script Build Phase
                pbx.AddShellScriptBuildPhase(
                    mainTarget,
                    "Firebase Crashlytics dSYM Upload",
                    "/bin/sh",
                    "\"${BUILD_DIR%/Build/*}/SourcePackages/checkouts/firebase-ios-sdk/Crashlytics/upload-symbols\" -gsp \"${PROJECT_DIR}/GoogleService-Info.plist\" -p ios \"${DWARF_DSYM_FOLDER_PATH}\" || true",
                    new List<string>
                    {
                        "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}",
                        "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Resources/DWARF/${PRODUCT_NAME}",
                        "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Info.plist",
                        "$(TARGET_BUILD_DIR)/$(UNLOCALIZED_RESOURCES_FOLDER_PATH)/GoogleService-Info.plist",
                        "$(TARGET_BUILD_DIR)/$(EXECUTABLE_PATH)",
                        "$(BUILT_PRODUCTS_DIR)/$(INFOPLIST_PATH)"
                    });

                pbx.WriteToFile(pbxPath);
            }

            // Wire FirebaseCore + FirebaseCrashlytics + FirebaseAnalytics via Swift Package Manager helper
            // (GoogleService-Info.plist is already added cleanly to mainTarget above via PBXProject.AddFile)
            TryAttachSpmPackage(report.summary.outputPath, FirebaseIosSdkUrl, FirebaseIosSdkVersion,
                new[] { "FirebaseCore", "FirebaseCrashlytics", "FirebaseAnalytics" });

            var spmProducts = new List<string> { "FirebaseCore", "FirebaseCrashlytics", "FirebaseAnalytics" };
            if (adsEnabled)
            {
                // GoogleMobileAds 13.13.0 SPM automatically bundles GoogleUserMessagingPlatform (UMP).
                TryAttachSpmPackage(report.summary.outputPath, GoogleMobileAdsIosSpmUrl, GoogleMobileAdsIosSpmVersion,
                    new[] { "GoogleMobileAds" });
                spmProducts.Add("GoogleMobileAds");
            }

            StripStrayGameAssemblyCrashlyticsRunPhase(pbxPath);
            EnsureSpmProductsOnMainAppTarget(pbxPath, spmProducts.ToArray());

            Debug.Log($"[OurWorld iOS Postprocess] Configured Info.plist, GoogleService-Info.plist, -ObjC, dSYM upload phase, and SPM products ({string.Join(", ", spmProducts)}) on Unity-iPhone (adsEnabled={adsEnabled}).");
        }

        private static void AddSkAdNetworkItems(PlistElementDict root, string[] networkIds)
        {
            PlistElementArray arr = root["SKAdNetworkItems"] as PlistElementArray ?? root.CreateArray("SKAdNetworkItems");
            var existing = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (PlistElement el in arr.values)
            {
                if (el is PlistElementDict d && d.values.TryGetValue("SKAdNetworkIdentifier", out PlistElement idEl))
                {
                    string s = idEl.AsString();
                    if (!string.IsNullOrEmpty(s)) existing.Add(s);
                }
            }
            for (int i = 0; i < networkIds.Length; i++)
            {
                if (existing.Add(networkIds[i]))
                {
                    PlistElementDict item = arr.AddDict();
                    item.SetString("SKAdNetworkIdentifier", networkIds[i]);
                }
            }
        }

        /// <summary>
        /// xcode_spm_setup picks `pbxproj.nativeTargets.first`, which in Unity exports is often `Unity-iPhone Tests`
        /// instead of `Unity-iPhone`! This deterministically moves Firebase &amp; optional GoogleMobileAds
        /// packageProductDependencies + Frameworks build-phase entries onto the real `Unity-iPhone` main app target.
        /// </summary>
        private static void EnsureSpmProductsOnMainAppTarget(string pbxPath, string[] wantedProducts)
        {
            if (string.IsNullOrEmpty(pbxPath) || !File.Exists(pbxPath) || wantedProducts == null || wantedProducts.Length == 0) return;
            try
            {
                string txt = File.ReadAllText(pbxPath);
                var prodDeps = new List<(string guid, string name)>();
                var buildFiles = new List<(string guid, string name)>();

                foreach (string prod in wantedProducts)
                {
                    // Find clean (non-TEMP) XCSwiftPackageProductDependency GUID
                    var pm = System.Text.RegularExpressions.Regex.Match(
                        txt,
                        @"([A-F0-9]{24})\s*/\*\s*" + prod + @"\s*\*/\s*=\s*\{\s*isa\s*=\s*XCSwiftPackageProductDependency;",
                        System.Text.RegularExpressions.RegexOptions.Singleline);
                    if (!pm.Success) continue;
                    string prodGuid = pm.Groups[1].Value;
                    prodDeps.Add((prodGuid, prod));

                    // Find matching PBXBuildFile referencing this productRef
                    var bfm = System.Text.RegularExpressions.Regex.Match(
                        txt,
                        @"([A-F0-9]{24})\s*/\*\s*" + prod + @" in Frameworks\s*\*/\s*=\s*\{isa = PBXBuildFile;\s*productRef = " + prodGuid + @"\s*/\*\s*" + prod + @"\s*\*/;\s*\};");
                    if (bfm.Success)
                    {
                        buildFiles.Add((bfm.Groups[1].Value, prod));
                    }
                }

                if (prodDeps.Count == 0 || buildFiles.Count == 0)
                {
                    Debug.LogWarning("[OurWorld iOS Postprocess] Could not locate Firebase SPM products to attach to Unity-iPhone.");
                    return;
                }

                // 1. Remove any Firebase packageProductDependencies / Frameworks lines from all targets first
                foreach (var p in prodDeps)
                {
                    txt = System.Text.RegularExpressions.Regex.Replace(
                        txt, @"\r?\n\t+" + p.guid + @"\s*/\*\s*" + p.name + @"\s*\*/,", string.Empty);
                }
                foreach (string prod in wantedProducts)
                {
                    txt = System.Text.RegularExpressions.Regex.Replace(
                        txt, @"\r?\n\t+[A-F0-9]{24}\s*/\*\s*" + prod + @" in Frameworks\s*\*/,", string.Empty);
                }

                // 2. Locate Unity-iPhone native target & its Frameworks build phase
                var mainTargetMatch = System.Text.RegularExpressions.Regex.Match(
                    txt,
                    @"([A-F0-9]{24})\s*/\* Unity-iPhone \*/\s*=\s*\{\s*isa = PBXNativeTarget;.*?\n\t\t\};",
                    System.Text.RegularExpressions.RegexOptions.Singleline);
                if (!mainTargetMatch.Success)
                {
                    Debug.LogWarning("[OurWorld iOS Postprocess] Unity-iPhone target not found in project.pbxproj.");
                    return;
                }

                string mainTargetBlock = mainTargetMatch.Value;
                var fwPhaseIdMatch = System.Text.RegularExpressions.Regex.Match(
                    mainTargetBlock, @"([A-F0-9]{24})\s*/\* Frameworks \*/");
                if (!fwPhaseIdMatch.Success) return;
                string mainFwPhaseGuid = fwPhaseIdMatch.Groups[1].Value;

                // Build packageProductDependencies list for Unity-iPhone
                var depSb = new System.Text.StringBuilder();
                depSb.Append("\t\t\tpackageProductDependencies = (\n");
                foreach (var p in prodDeps)
                {
                    depSb.Append($"\t\t\t\t{p.guid} /* {p.name} */,\n");
                }
                depSb.Append("\t\t\t);\n");

                string updatedMainTarget;
                if (mainTargetBlock.Contains("packageProductDependencies = ("))
                {
                    updatedMainTarget = System.Text.RegularExpressions.Regex.Replace(
                        mainTargetBlock,
                        @"\t+packageProductDependencies = \(.*?\);\r?\n",
                        depSb.ToString(),
                        System.Text.RegularExpressions.RegexOptions.Singleline);
                }
                else
                {
                    updatedMainTarget = mainTargetBlock.Replace(
                        "\t\t\tproductName =",
                        depSb.ToString() + "\t\t\tproductName =");
                }
                txt = txt.Replace(mainTargetBlock, updatedMainTarget);

                // 3. Add all 3 Firebase Frameworks entries to Unity-iPhone's Frameworks phase
                var fwBlockMatch = System.Text.RegularExpressions.Regex.Match(
                    txt,
                    mainFwPhaseGuid + @"\s*/\* Frameworks \*/\s*=\s*\{.*?\n\t\t\};",
                    System.Text.RegularExpressions.RegexOptions.Singleline);
                if (fwBlockMatch.Success)
                {
                    string fwBlock = fwBlockMatch.Value;
                    var fwInsert = new System.Text.StringBuilder();
                    foreach (var bf in buildFiles)
                    {
                        fwInsert.Append($"\n\t\t\t\t{bf.guid} /* {bf.name} in Frameworks */,");
                    }
                    string updatedFwBlock = fwBlock.Replace("files = (", "files = (" + fwInsert);
                    txt = txt.Replace(fwBlock, updatedFwBlock);
                }

                File.WriteAllText(pbxPath, txt);
                Debug.Log($"[OurWorld iOS Postprocess] Verified & linked {prodDeps.Count} Firebase SPM products ({string.Join(", ", wantedProducts)}) onto Unity-iPhone main target.");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OurWorld iOS Postprocess] Failed moving Firebase SPM products to Unity-iPhone: {ex.Message}");
            }
        }

        /// <summary>
        /// xcode_spm_setup can attach an extra Crashlytics/run shell phase onto the static GameAssembly target,
        /// which has no GoogleService-Info.plist and fails xcodebuild archive. Keep only our Unity-iPhone dSYM phase.
        /// </summary>
        private static void StripStrayGameAssemblyCrashlyticsRunPhase(string pbxPath)
        {
            if (string.IsNullOrEmpty(pbxPath) || !File.Exists(pbxPath)) return;
            try
            {
                string txt = File.ReadAllText(pbxPath);
                var phaseMatch = System.Text.RegularExpressions.Regex.Match(
                    txt,
                    @"([A-F0-9]{24})\s*/\* [^*]+ \*/\s*=\s*\{\s*isa\s*=\s*PBXShellScriptBuildPhase;(?:(?!\r?\n\t\t\};).)*?Crashlytics/run(?:(?!\r?\n\t\t\};).)*?\r?\n\t\t\};",
                    System.Text.RegularExpressions.RegexOptions.Singleline);
                if (!phaseMatch.Success) return;

                string guid = phaseMatch.Groups[1].Value;
                txt = System.Text.RegularExpressions.Regex.Replace(txt, @"\r?\n\t+" + guid + @"\s*/\* ShellScript \*/,", string.Empty);
                txt = txt.Replace(phaseMatch.Value, string.Empty);
                File.WriteAllText(pbxPath, txt);
                Debug.Log($"[OurWorld iOS Postprocess] Stripped stray GameAssembly Crashlytics/run script phase ({guid}).");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OurWorld iOS Postprocess] Failed stripping stray Crashlytics/run phase: {ex.Message}");
            }
        }

        private static void TryAttachSpmPackage(string xcodeOutputDir, string repoUrl, string version, string[] products)
        {
            string xcodeProj = Path.Combine(xcodeOutputDir, "Unity-iPhone.xcodeproj");
            string spmToolDir = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                ".gemini/config/plugins/firebase/skills/xcode_project_setup/scripts/xcode_spm_setup");

            if (!Directory.Exists(xcodeProj) || !Directory.Exists(spmToolDir) || products == null || products.Length == 0)
            {
                return;
            }

            string productsArg = string.Join(" ", products);
            string args = $"run --package-path \"{spmToolDir}\" xcode_spm_setup \"{xcodeProj}\" {repoUrl} {version} {productsArg}";

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("swift", args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return;
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(120000);
                    if (proc.ExitCode == 0)
                    {
                        Debug.Log($"[OurWorld iOS Postprocess] Swift Package ({productsArg}) linked successfully.\n{stdout}");
                    }
                    else
                    {
                        Debug.LogWarning($"[OurWorld iOS Postprocess] xcode_spm_setup ({productsArg}) exited with {proc.ExitCode}: {stderr}");
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OurWorld iOS Postprocess] Swift SPM setup skipped: {ex.Message}");
            }
        }
    }
#endif
}
