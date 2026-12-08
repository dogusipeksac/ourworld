#if UNITY_EDITOR
using System.IO;
using OurWorld.Core;
using OurWorld.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Automatically writes PlayerSettings Android bundleVersionCode and iOS buildNumber into
    /// Assets/GRIDROAM/Resources/OurWorldBuildInfo.txt before every build and on Editor load
    /// (identical pattern to Kube 2026's KubeBuildInfoWriter).
    /// Also provides Play Mode preview menu items to QA Soft Update, Force Update, and Maintenance overlays.
    /// </summary>
    public sealed class OurWorldBuildInfoWriter : IPreprocessBuildWithReport
    {
        private const string BuildInfoAssetPath = "Assets/GRIDROAM/Resources/OurWorldBuildInfo.txt";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Write(forceImport: true);
        }

        [InitializeOnLoadMethod]
        private static void OnEditorLoad()
        {
            EditorApplication.delayCall += () => Write(forceImport: false);
        }

        [MenuItem("GRIDROAM/Remote Config/Refresh OurWorldBuildInfo.txt")]
        public static void WriteFromMenu()
        {
            Write(forceImport: true);
            EditorUtility.DisplayDialog(
                "OurWorld Build Info",
                $"{BuildInfoAssetPath} güncellendi:\nandroid={Mathf.Max(1, PlayerSettings.Android.bundleVersionCode)}\nios={ResolveIosBuildNumber()}",
                "Tamam");
        }

        [MenuItem("GRIDROAM/Remote Config/Force Refresh Remote Config (Play Mode)")]
        private static void MenuForceRefresh()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Remote Config", "Bu araç Play Mode açıkken çalışır.", "Tamam");
                return;
            }

            if (AppUpdateService.Instance != null)
            {
                AppUpdateService.Instance.CheckForUpdates(forceNetwork: true);
            }
        }

        [MenuItem("GRIDROAM/Remote Config/Preview Soft Update Overlay (Play Mode)")]
        private static void MenuPreviewSoftUpdate()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Remote Config", "Önizleme için Play Mode'u başlatın.", "Tamam");
                return;
            }

            AppUpdateOverlay.Show(new UpdateInfo
            {
                LatestVersionCode = AppVersionCode.Current + 1,
                MinRequiredVersionCode = AppVersionCode.Current,
                Title = "Yeni sürüm hazır",
                Description = "OurWorld için yeni bir sürüm yayınlandı. Oyuncuların istediği yenilikler için hemen güncelleyin.",
                ForceUpdate = false,
                IsMaintenance = false,
                ConfirmButtonText = "Güncelle",
                CancelButtonText = "Sonra",
                AndroidStoreUrl = UpdateConfigKeys.DefaultAndroidStoreUrl,
                IosStoreUrl = UpdateConfigKeys.DefaultIosStoreUrl
            });
        }

        [MenuItem("GRIDROAM/Remote Config/Preview Force Update Overlay (Play Mode)")]
        private static void MenuPreviewForceUpdate()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Remote Config", "Önizleme için Play Mode'u başlatın.", "Tamam");
                return;
            }

            AppUpdateOverlay.Show(new UpdateInfo
            {
                LatestVersionCode = AppVersionCode.Current + 1,
                MinRequiredVersionCode = AppVersionCode.Current + 1,
                Title = "Yeni sürüm hazır",
                Description = "Devam etmek için OurWorld'ün en güncel sürümünü indirmeniz gerekiyor.",
                ForceUpdate = true,
                IsMaintenance = false,
                ConfirmButtonText = "Güncelle",
                CancelButtonText = null,
                AndroidStoreUrl = UpdateConfigKeys.DefaultAndroidStoreUrl,
                IosStoreUrl = UpdateConfigKeys.DefaultIosStoreUrl
            });
        }

        [MenuItem("GRIDROAM/Remote Config/Preview Maintenance Overlay (Play Mode)")]
        private static void MenuPreviewMaintenance()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Remote Config", "Önizleme için Play Mode'u başlatın.", "Tamam");
                return;
            }

            AppUpdateOverlay.Show(new UpdateInfo
            {
                LatestVersionCode = -1,
                MinRequiredVersionCode = -1,
                Title = "Bakım çalışması",
                Description = "OurWorld kısa süreli bakımda. Lütfen birkaç dakika sonra tekrar deneyin.",
                ForceUpdate = true,
                IsMaintenance = true,
                ConfirmButtonText = string.Empty,
                CancelButtonText = null,
                AndroidStoreUrl = UpdateConfigKeys.DefaultAndroidStoreUrl,
                IosStoreUrl = UpdateConfigKeys.DefaultIosStoreUrl
            }, onRetryMaintenance: () =>
            {
                if (AppUpdateService.Instance != null)
                {
                    AppUpdateService.Instance.CheckForUpdates(forceNetwork: true);
                }
            });
        }

        [MenuItem("GRIDROAM/Remote Config/Hide Update Overlay (Play Mode)")]
        private static void MenuHideOverlay()
        {
            if (Application.isPlaying)
            {
                AppUpdateOverlay.Hide();
            }
        }

        public static void Write(bool forceImport)
        {
            int android = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode);
            int ios = ResolveIosBuildNumber();

            string fullPath = Path.GetFullPath(BuildInfoAssetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string content = $"android={android}\nios={ios}\n";
            bool changed = !File.Exists(fullPath) || File.ReadAllText(fullPath) != content;
            if (changed)
            {
                File.WriteAllText(fullPath, content);
                AssetDatabase.ImportAsset(BuildInfoAssetPath);
                Debug.Log($"[OurWorld] OurWorldBuildInfo güncellendi: android={android} ios={ios}");
            }
            else if (forceImport)
            {
                AssetDatabase.ImportAsset(BuildInfoAssetPath);
            }
        }

        private static int ResolveIosBuildNumber()
        {
            string raw = PlayerSettings.iOS.buildNumber;
            return int.TryParse(raw, out int parsed) && parsed > 0 ? parsed : 1;
        }
    }
}
#endif
