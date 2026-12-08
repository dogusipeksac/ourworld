using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OurWorld.Core;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// EditMode tests verifying OurWorld's Firebase Remote Config Soft Update, Force Update,
    /// and Maintenance decision rules (Kube 2026 parity) plus JSON parsing &amp; template schema completeness.
    /// </summary>
    public sealed class AppUpdateRemoteConfigTests
    {
        [TearDown]
        public void TearDown()
        {
            UpdateDecisionRuntime.Clear();
        }

        [Test]
        public void UpToDateBuild_ReturnsNull_OnBothPlatforms()
        {
            Dictionary<string, string> entries = UpdateConfigKeys.Defaults();
            entries[UpdateConfigKeys.IosLatest] = "18";
            entries[UpdateConfigKeys.IosMin] = "1";
            entries[UpdateConfigKeys.IosForce] = "false";
            entries[UpdateConfigKeys.AndroidLatest] = "5";
            entries[UpdateConfigKeys.AndroidMin] = "1";
            entries[UpdateConfigKeys.AndroidForce] = "false";

            UpdateDecisionRuntime.ApplyEntries(entries);

            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(18, "tr", useIosPlatform: true));
            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(19, "tr", useIosPlatform: true));
            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(5, "en", useIosPlatform: false));
            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(6, "en", useIosPlatform: false));
        }

        [Test]
        public void SoftUpdate_WhenLatestGreaterThanCurrent_AndForceDisabled()
        {
            Dictionary<string, string> entries = UpdateConfigKeys.Defaults();
            entries[UpdateConfigKeys.IosLatest] = "19";
            entries[UpdateConfigKeys.IosMin] = "18";
            entries[UpdateConfigKeys.IosForce] = "false";

            UpdateDecisionRuntime.ApplyEntries(entries);

            UpdateInfo trInfo = UpdateDecisionRuntime.BuildUpdateInfo(18, "tr", useIosPlatform: true);
            Assert.IsNotNull(trInfo);
            Assert.IsFalse(trInfo.IsMaintenance);
            Assert.IsFalse(trInfo.ForceUpdate);
            Assert.AreEqual(19, trInfo.LatestVersionCode);
            Assert.AreEqual("Güncelle", trInfo.ConfirmButtonText);
            Assert.AreEqual("Sonra", trInfo.CancelButtonText);

            UpdateInfo enInfo = UpdateDecisionRuntime.BuildUpdateInfo(18, "en", useIosPlatform: true);
            Assert.IsNotNull(enInfo);
            Assert.IsFalse(enInfo.ForceUpdate);
            Assert.AreEqual("Update", enInfo.ConfirmButtonText);
            Assert.AreEqual("Later", enInfo.CancelButtonText);
        }

        [Test]
        public void ForceUpdate_OnlyTriggers_WhenForceTrue_AndCurrentBelowMinRequired()
        {
            Dictionary<string, string> entries = UpdateConfigKeys.Defaults();
            entries[UpdateConfigKeys.IosLatest] = "20";
            entries[UpdateConfigKeys.IosMin] = "18";
            entries[UpdateConfigKeys.IosForce] = "true";

            UpdateDecisionRuntime.ApplyEntries(entries);

            // Build 17 < min 18 -> FORCE (no Cancel button)
            UpdateInfo forced = UpdateDecisionRuntime.BuildUpdateInfo(17, "tr", useIosPlatform: true);
            Assert.IsNotNull(forced);
            Assert.IsFalse(forced.IsMaintenance);
            Assert.IsTrue(forced.ForceUpdate);
            Assert.IsNull(forced.CancelButtonText);
            Assert.AreEqual("Güncelle", forced.ConfirmButtonText);

            // Build 18 >= min 18, still < latest 20 -> SOFT (has Cancel button)
            UpdateInfo soft = UpdateDecisionRuntime.BuildUpdateInfo(18, "tr", useIosPlatform: true);
            Assert.IsNotNull(soft);
            Assert.IsFalse(soft.IsMaintenance);
            Assert.IsFalse(soft.ForceUpdate);
            Assert.AreEqual("Sonra", soft.CancelButtonText);

            // Build 20 == latest 20 -> None
            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(20, "tr", useIosPlatform: true));
        }

        [Test]
        public void MaintenanceMode_OverridesEverything_AndIsPlatformIsolated()
        {
            Dictionary<string, string> entries = UpdateConfigKeys.Defaults();
            entries[UpdateConfigKeys.MaintenanceIosEnabled] = "true";
            entries[UpdateConfigKeys.MaintenanceAndroidEnabled] = "false";
            entries[UpdateConfigKeys.IosLatest] = "1";
            entries[UpdateConfigKeys.AndroidLatest] = "1";

            UpdateDecisionRuntime.ApplyEntries(entries);

            UpdateInfo ios = UpdateDecisionRuntime.BuildUpdateInfo(99, "tr", useIosPlatform: true);
            Assert.IsNotNull(ios);
            Assert.IsTrue(ios.IsMaintenance);
            Assert.IsTrue(ios.ForceUpdate);
            Assert.IsNull(ios.CancelButtonText);
            Assert.AreEqual("Bakım çalışması", ios.Title);

            // Android must remain unaffected when only iOS maintenance is enabled
            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(1, "tr", useIosPlatform: false));
        }

        [Test]
        public void PlatformKeys_AreStrictlyIsolated_AndroidDoesNotTriggerIos()
        {
            Dictionary<string, string> entries = UpdateConfigKeys.Defaults();
            entries[UpdateConfigKeys.AndroidLatest] = "50";
            entries[UpdateConfigKeys.AndroidMin] = "50";
            entries[UpdateConfigKeys.AndroidForce] = "true";
            entries[UpdateConfigKeys.IosLatest] = "18";
            entries[UpdateConfigKeys.IosMin] = "1";
            entries[UpdateConfigKeys.IosForce] = "false";

            UpdateDecisionRuntime.ApplyEntries(entries);

            UpdateInfo android = UpdateDecisionRuntime.BuildUpdateInfo(1, "en", useIosPlatform: false);
            Assert.IsNotNull(android);
            Assert.IsTrue(android.ForceUpdate);

            Assert.IsNull(UpdateDecisionRuntime.BuildUpdateInfo(18, "en", useIosPlatform: true));
        }

        [Test]
        public void RestJsonParser_HandlesUnicodeEscapes_BracesInStrings_AndStates()
        {
            string payload =
                "{\n" +
                "  \"entries\": {\n" +
                "    \"update_ios_latest_version_code\": \"19\",\n" +
                "    \"update_ios_min_required_version_code\": \"18.0\",\n" +
                "    \"update_ios_force_update\": \"true\",\n" +
                "    \"update_title_tr\": \"Yeni s\\u00fcr\\u00fcm {v1.0.19} haz\\u0131r!\",\n" +
                "    \"update_message_tr\": \"G\\u00fcncelle \\\"hemen\\\" \\n detaylar {burada}\"\n" +
                "  },\n" +
                "  \"state\": \"UPDATE\"\n" +
                "}";

            Assert.AreEqual("UPDATE", AppUpdateService.ParseResponseState(payload));
            Dictionary<string, string> parsed = AppUpdateService.ParseEntries(payload);
            Assert.IsNotNull(parsed);
            Assert.AreEqual(5, parsed.Count);
            Assert.AreEqual("Yeni sürüm {v1.0.19} hazır!", parsed[UpdateConfigKeys.TitleTr]);
            Assert.AreEqual("Güncelle \"hemen\" \n detaylar {burada}", parsed[UpdateConfigKeys.MessageTr]);

            UpdateDecisionRuntime.ApplyEntries(parsed);
            UpdateInfo info = UpdateDecisionRuntime.BuildUpdateInfo(17, "tr", useIosPlatform: true);
            Assert.IsNotNull(info);
            Assert.IsTrue(info.ForceUpdate);
            Assert.AreEqual("Yeni sürüm {v1.0.19} hazır!", info.Title);

            Assert.AreEqual("NO_TEMPLATE", AppUpdateService.ParseResponseState("{\"state\":\"NO_TEMPLATE\"}"));
            Assert.AreEqual("NO_CHANGE", AppUpdateService.ParseResponseState("{\"state\":\"NO_CHANGE\"}"));
        }

        [Test]
        public void RemoteConfigTemplateFile_ContainsAll22KubeParityKeys()
        {
            string templatePath = Path.GetFullPath("remote_config.json");
            Assert.IsTrue(File.Exists(templatePath), "remote_config.json must exist at project root.");
            string json = File.ReadAllText(templatePath);

            foreach (string key in UpdateConfigKeys.Defaults().Keys)
            {
                StringAssert.Contains($"\"{key}\"", json, $"Missing Remote Config parameter '{key}' in remote_config.json");
            }
        }
    }
}
