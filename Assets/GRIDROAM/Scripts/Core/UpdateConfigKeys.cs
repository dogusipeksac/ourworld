using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace OurWorld.Core
{
    /// <summary>
    /// Firebase Remote Config parameter keys — identical 22-key schema to Kube 2026 &amp; Daily Hydrate.
    /// Supports Maintenance mode, Force Update, and Soft Update independently for Android &amp; iOS.
    /// </summary>
    public static class UpdateConfigKeys
    {
        public const string MaintenanceAndroidEnabled = "maintenance_android_enabled";
        public const string MaintenanceIosEnabled = "maintenance_ios_enabled";

        public const string AndroidLatest = "update_android_latest_version_code";
        public const string AndroidMin = "update_android_min_required_version_code";
        public const string AndroidForce = "update_android_force_update";
        public const string AndroidStoreUrl = "update_android_store_url";

        public const string IosLatest = "update_ios_latest_version_code";
        public const string IosMin = "update_ios_min_required_version_code";
        public const string IosForce = "update_ios_force_update";
        public const string IosStoreUrl = "update_ios_store_url";

        public const string TitleTr = "update_title_tr";
        public const string TitleEn = "update_title_en";
        public const string MessageTr = "update_message_tr";
        public const string MessageEn = "update_message_en";
        public const string ConfirmTr = "update_confirm_tr";
        public const string ConfirmEn = "update_confirm_en";
        public const string CancelTr = "update_cancel_tr";
        public const string CancelEn = "update_cancel_en";

        public const string MaintTitleTr = "maintenance_title_tr";
        public const string MaintTitleEn = "maintenance_title_en";
        public const string MaintMessageTr = "maintenance_message_tr";
        public const string MaintMessageEn = "maintenance_message_en";

        public const string DefaultAndroidStoreUrl = "https://play.google.com/store/apps/details?id=com.dogusipeksac.ourworld";
        public const string DefaultIosStoreUrl = "https://apps.apple.com/app/id6838324963";

        /// <summary>Baseline in-app defaults matching remote_config.json (Kube 2026 RemoteConfigKeys.Defaults parity).</summary>
        public static Dictionary<string, string> Defaults()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { MaintenanceAndroidEnabled, "false" },
                { MaintenanceIosEnabled, "false" },
                { AndroidLatest, "0" },
                { AndroidMin, "0" },
                { AndroidForce, "false" },
                { AndroidStoreUrl, DefaultAndroidStoreUrl },
                { IosLatest, "0" },
                { IosMin, "0" },
                { IosForce, "false" },
                { IosStoreUrl, DefaultIosStoreUrl },
                { TitleTr, "Yeni sürüm hazır" },
                { TitleEn, "Update available" },
                { MessageTr, "OurWorld için yeni bir sürüm yayınlandı. Oyuncuların istediği yenilikler için hemen güncelleyin." },
                { MessageEn, "A new version of OurWorld is available. Update now for the latest community improvements." },
                { ConfirmTr, "Güncelle" },
                { ConfirmEn, "Update" },
                { CancelTr, "Sonra" },
                { CancelEn, "Later" },
                { MaintTitleTr, "Bakım çalışması" },
                { MaintTitleEn, "Maintenance" },
                { MaintMessageTr, "OurWorld kısa süreli bakımda. Lütfen birkaç dakika sonra tekrar deneyin." },
                { MaintMessageEn, "OurWorld is temporarily under maintenance. Please try again in a few minutes." }
            };
        }
    }

    public sealed class UpdateInfo
    {
        public int LatestVersionCode;
        public int MinRequiredVersionCode;
        public string Title;
        public string Description;
        public bool ForceUpdate;
        public bool IsMaintenance;
        public string ConfirmButtonText;
        public string CancelButtonText;
        public string AndroidStoreUrl;
        public string IosStoreUrl;

        public string StoreUrl
        {
            get
            {
#if UNITY_IOS
                if (!string.IsNullOrEmpty(IosStoreUrl)) return IosStoreUrl;
                return UpdateConfigKeys.DefaultIosStoreUrl;
#else
                if (!string.IsNullOrEmpty(AndroidStoreUrl)) return AndroidStoreUrl;
                return UpdateConfigKeys.DefaultAndroidStoreUrl;
#endif
            }
        }
    }

    /// <summary>
    /// Evaluates Remote Config entries into Maintenance / Force Update / Soft Update / None decisions.
    /// Identical decision tree to Kube 2026's UpdateRuntime:
    /// 1) maintenance_*_enabled == true -> Maintenance Gate (blocking, non-dismissible)
    /// 2) latest &gt; currentVersionCode -&gt; Update Gate
    /// 3) force_update == true &amp;&amp; currentVersionCode &lt; minRequired -&gt; Force Update (no Later button)
    /// 4) Otherwise -&gt; Soft Update (Update + Later)
    /// </summary>
    public static class UpdateDecisionRuntime
    {
        private static bool _maintenanceAndroid;
        private static bool _maintenanceIos;
        private static long _androidLatest;
        private static long _androidMin;
        private static bool _androidForce;
        private static string _androidStoreUrl = string.Empty;
        private static long _iosLatest;
        private static long _iosMin;
        private static bool _iosForce;
        private static string _iosStoreUrl = string.Empty;

        private static string _titleTr = string.Empty;
        private static string _titleEn = string.Empty;
        private static string _messageTr = string.Empty;
        private static string _messageEn = string.Empty;
        private static string _confirmTr = string.Empty;
        private static string _confirmEn = string.Empty;
        private static string _cancelTr = string.Empty;
        private static string _cancelEn = string.Empty;
        private static string _maintTitleTr = string.Empty;
        private static string _maintTitleEn = string.Empty;
        private static string _maintMessageTr = string.Empty;
        private static string _maintMessageEn = string.Empty;

        public static bool HasAppliedEntries { get; private set; }

        public static void ApplyEntries(Dictionary<string, string> entries)
        {
            if (entries == null)
            {
                Clear();
                return;
            }

            _maintenanceAndroid = GetBool(entries, UpdateConfigKeys.MaintenanceAndroidEnabled);
            _maintenanceIos = GetBool(entries, UpdateConfigKeys.MaintenanceIosEnabled);

            _androidLatest = GetLong(entries, UpdateConfigKeys.AndroidLatest);
            _androidMin = GetLong(entries, UpdateConfigKeys.AndroidMin);
            _androidForce = GetBool(entries, UpdateConfigKeys.AndroidForce);
            _androidStoreUrl = GetStr(entries, UpdateConfigKeys.AndroidStoreUrl);

            _iosLatest = GetLong(entries, UpdateConfigKeys.IosLatest);
            _iosMin = GetLong(entries, UpdateConfigKeys.IosMin);
            _iosForce = GetBool(entries, UpdateConfigKeys.IosForce);
            _iosStoreUrl = GetStr(entries, UpdateConfigKeys.IosStoreUrl);

            _titleTr = GetStr(entries, UpdateConfigKeys.TitleTr);
            _titleEn = GetStr(entries, UpdateConfigKeys.TitleEn);
            _messageTr = GetStr(entries, UpdateConfigKeys.MessageTr);
            _messageEn = GetStr(entries, UpdateConfigKeys.MessageEn);
            _confirmTr = GetStr(entries, UpdateConfigKeys.ConfirmTr);
            _confirmEn = GetStr(entries, UpdateConfigKeys.ConfirmEn);
            _cancelTr = GetStr(entries, UpdateConfigKeys.CancelTr);
            _cancelEn = GetStr(entries, UpdateConfigKeys.CancelEn);

            _maintTitleTr = GetStr(entries, UpdateConfigKeys.MaintTitleTr);
            _maintTitleEn = GetStr(entries, UpdateConfigKeys.MaintTitleEn);
            _maintMessageTr = GetStr(entries, UpdateConfigKeys.MaintMessageTr);
            _maintMessageEn = GetStr(entries, UpdateConfigKeys.MaintMessageEn);

            HasAppliedEntries = true;
        }

        public static void Clear()
        {
            _maintenanceAndroid = _maintenanceIos = _androidForce = _iosForce = false;
            _androidLatest = _androidMin = _iosLatest = _iosMin = 0;
            _androidStoreUrl = _iosStoreUrl = string.Empty;
            _titleTr = _titleEn = _messageTr = _messageEn = string.Empty;
            _confirmTr = _confirmEn = _cancelTr = _cancelEn = string.Empty;
            _maintTitleTr = _maintTitleEn = _maintMessageTr = _maintMessageEn = string.Empty;
            HasAppliedEntries = false;
        }

        public static UpdateInfo BuildUpdateInfo(int currentVersionCode, string languageCode) =>
            BuildUpdateInfo(currentVersionCode, languageCode, UseIosRemoteKeys);

        public static UpdateInfo BuildUpdateInfo(int currentVersionCode, string languageCode, bool useIosPlatform)
        {
            bool isTr = string.IsNullOrEmpty(languageCode) ||
                        languageCode.StartsWith("tr", StringComparison.OrdinalIgnoreCase);

            bool maintenance = useIosPlatform ? _maintenanceIos : _maintenanceAndroid;
            long latest = useIosPlatform ? _iosLatest : _androidLatest;
            long minRequired = useIosPlatform ? _iosMin : _androidMin;
            bool forceFlag = useIosPlatform ? _iosForce : _androidForce;

            if (maintenance)
            {
                Debug.Log($"[OurWorld Update] Maintenance active — platform={(useIosPlatform ? "ios" : "android")} current={currentVersionCode}");
                return new UpdateInfo
                {
                    LatestVersionCode = -1,
                    MinRequiredVersionCode = -1,
                    Title = Pick(isTr, _maintTitleTr, _maintTitleEn)
                            ?? (isTr ? "Bakım çalışması" : "Maintenance"),
                    Description = Pick(isTr, _maintMessageTr, _maintMessageEn)
                                  ?? (isTr
                                      ? "OurWorld şu an güncelleniyor. Lütfen kısa süre sonra tekrar deneyin."
                                      : "OurWorld is temporarily under maintenance. Please try again in a moment."),
                    ForceUpdate = true,
                    IsMaintenance = true,
                    ConfirmButtonText = string.Empty,
                    CancelButtonText = null,
                    AndroidStoreUrl = ResolveAndroidStore(),
                    IosStoreUrl = ResolveIosStore()
                };
            }

            if (latest <= 0 || latest <= currentVersionCode)
            {
                Debug.Log(
                    $"[OurWorld Update] No update — platform={(useIosPlatform ? "ios" : "android")} " +
                    $"current={currentVersionCode} latest={latest} min={minRequired} forceFlag={forceFlag} maint=false");
                return null;
            }

            bool isForce = forceFlag && currentVersionCode < minRequired;

            Debug.Log(
                $"[OurWorld Update] Decision — platform={(useIosPlatform ? "ios" : "android")} " +
                $"current={currentVersionCode} latest={latest} min={minRequired} force={isForce}");

            return new UpdateInfo
            {
                LatestVersionCode = (int)latest,
                MinRequiredVersionCode = (int)minRequired,
                Title = Pick(isTr, _titleTr, _titleEn)
                        ?? (isTr ? "Yeni sürüm hazır" : "Update available"),
                Description = Pick(isTr, _messageTr, _messageEn)
                              ?? (isTr
                                  ? "OurWorld için yeni bir sürüm yayınlandı. Oyuncuların istediği yenilikler için hemen güncelle!"
                                  : "A new version of OurWorld is available. Update now for the latest community features!"),
                ForceUpdate = isForce,
                IsMaintenance = false,
                ConfirmButtonText = Pick(isTr, _confirmTr, _confirmEn)
                                    ?? (isTr ? "Güncelle" : "Update"),
                CancelButtonText = isForce
                    ? null
                    : (Pick(isTr, _cancelTr, _cancelEn) ?? (isTr ? "Sonra" : "Later")),
                AndroidStoreUrl = ResolveAndroidStore(),
                IosStoreUrl = ResolveIosStore()
            };
        }

        private static bool UseIosRemoteKeys =>
#if UNITY_IOS && !UNITY_EDITOR
            true;
#elif UNITY_ANDROID && !UNITY_EDITOR
            false;
#elif UNITY_IOS
            true;
#else
            false;
#endif

        private static string ResolveAndroidStore() =>
            !string.IsNullOrEmpty(_androidStoreUrl)
                ? _androidStoreUrl
                : $"https://play.google.com/store/apps/details?id={Application.identifier}";

        private static string ResolveIosStore() =>
            !string.IsNullOrEmpty(_iosStoreUrl) ? _iosStoreUrl : UpdateConfigKeys.DefaultIosStoreUrl;

        private static string Pick(bool preferTr, string tr, string en) =>
            preferTr ? (NonEmpty(tr) ?? NonEmpty(en)) : (NonEmpty(en) ?? NonEmpty(tr));

        private static string NonEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static string GetStr(Dictionary<string, string> d, string key) =>
            d.TryGetValue(key, out string v) && v != null ? v.Trim() : string.Empty;

        private static bool GetBool(Dictionary<string, string> d, string key)
        {
            if (!d.TryGetValue(key, out string v) || string.IsNullOrWhiteSpace(v)) return false;
            string s = v.Trim().ToLowerInvariant();
            if (bool.TryParse(s, out bool parsed)) return parsed;
            if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n)) return n != 0;
            return s == "yes" || s == "on";
        }

        private static long GetLong(Dictionary<string, string> d, string key)
        {
            if (!d.TryGetValue(key, out string v) || string.IsNullOrWhiteSpace(v)) return 0;
            string s = v.Trim();
            if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n)) return n;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double dbl)) return (long)dbl;
            return 0;
        }
    }
}
