using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Networking;

namespace OurWorld.Core
{
    /// <summary>
    /// Fetches Firebase Remote Config over REST (`ourworld-dd8dc`) on launch &amp; foreground resume
    /// and displays OurWorld's fullscreen Maintenance / Force Update / Soft Update gate (Kube 2026 pattern).
    /// Zero C++ SDK dependencies — works identically on Android, iOS, iOS Simulator, and Unity Editor.
    /// </summary>
    public class AppUpdateService : MonoBehaviour
    {
        public static AppUpdateService Instance { get; private set; }

        private const float ReleaseFetchIntervalSeconds = 300f; // 5 minutes in release; instant in Debug/Editor
        private const float ResumeDebounceSeconds = 1.0f;
        private const string PrefAppInstanceId = "gr_rc_instance_id";

        /// <summary>True once the initial startup Remote Config fetch has completed (or timed out / skipped offline).</summary>
        public bool HasCompletedInitialCheck { get; private set; }

        [Serializable]
        private class FirebaseConfig
        {
            public string projectId;
            public string apiKey;
            public string androidApiKey;
            public string iosApiKey;
            public string androidAppId;
            public string iosAppId;

            public string ActiveApiKey
            {
                get
                {
#if UNITY_IOS && !UNITY_EDITOR
                    if (!string.IsNullOrWhiteSpace(iosApiKey)) return iosApiKey;
#elif UNITY_ANDROID && !UNITY_EDITOR
                    if (!string.IsNullOrWhiteSpace(androidApiKey)) return androidApiKey;
#endif
                    if (!string.IsNullOrWhiteSpace(apiKey)) return apiKey;
                    if (!string.IsNullOrWhiteSpace(androidApiKey)) return androidApiKey;
                    return iosApiKey;
                }
            }

            public string ActiveAppId
            {
                get
                {
#if UNITY_IOS
                    if (!string.IsNullOrWhiteSpace(iosAppId)) return iosAppId;
#endif
                    if (!string.IsNullOrWhiteSpace(androidAppId)) return androidAppId;
                    return iosAppId;
                }
            }
        }

        [Serializable]
        private class RemoteConfigFetchRequest
        {
            public string appId;
            public string appInstanceId;
            public string platformVersion;
            public string appVersion;
            public string languageCode;
            public string countryCode;
            public string sdkVersion;
        }

        private FirebaseConfig _config;
        private bool _fetching;
        private float _lastFetchTime = -9999f;
        private float _lastResumeCheckTime = -9999f;
        private int _dismissedSoftVersion = -1;
        private bool _subscribedLanguage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("AppUpdateService");
            DontDestroyOnLoad(go);
            go.AddComponent<AppUpdateService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadConfig();
        }

        private void Start()
        {
            TrySubscribeLanguage();
            CheckForUpdates(forceNetwork: true);
        }

        private void OnDestroy()
        {
            if (_subscribedLanguage && LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
                _subscribedLanguage = false;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) return;
            HandleForegroundResume();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) return;
            HandleForegroundResume();
        }

        private void HandleForegroundResume()
        {
            if (Time.unscaledTime - _lastResumeCheckTime < ResumeDebounceSeconds) return;
            _lastResumeCheckTime = Time.unscaledTime;

            bool forceRefresh = AppUpdateOverlay.IsShowing || Debug.isDebugBuild;
            CheckForUpdates(forceNetwork: forceRefresh);
        }

        private void TrySubscribeLanguage()
        {
            if (_subscribedLanguage || LocalizationService.Instance == null) return;
            LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            _subscribedLanguage = true;
        }

        private void HandleLanguageChanged(string _)
        {
            if (UpdateDecisionRuntime.HasAppliedEntries)
            {
                EvaluateAndDisplay();
            }
        }

        public void CheckForUpdates(bool forceNetwork = false)
        {
            TrySubscribeLanguage();

            if (_fetching) return;
            if (_config == null ||
                string.IsNullOrWhiteSpace(_config.projectId) ||
                string.IsNullOrWhiteSpace(_config.ActiveApiKey) ||
                string.IsNullOrWhiteSpace(_config.ActiveAppId))
            {
                HasCompletedInitialCheck = true;
                return;
            }

            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                HasCompletedInitialCheck = true;
                return;
            }

            if (!forceNetwork && !Debug.isDebugBuild && Time.unscaledTime - _lastFetchTime < ReleaseFetchIntervalSeconds)
            {
                EvaluateAndDisplay();
                HasCompletedInitialCheck = true;
                return;
            }

            StartCoroutine(FetchAndEvaluateRoutine());
        }

        private IEnumerator FetchAndEvaluateRoutine()
        {
            _fetching = true;

            string instanceId = PlayerPrefs.GetString(PrefAppInstanceId, string.Empty);
            if (string.IsNullOrEmpty(instanceId))
            {
                instanceId = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(PrefAppInstanceId, instanceId);
                PlayerPrefs.Save();
            }

            string url = $"https://firebaseremoteconfig.googleapis.com/v1/projects/{_config.projectId}/namespaces/firebase:fetch?key={UnityWebRequest.EscapeURL(_config.ActiveApiKey)}";
            string langCode = LocalizationService.Instance != null ? LocalizationService.Instance.CurrentLanguage : "tr";

            RemoteConfigFetchRequest payload = new RemoteConfigFetchRequest
            {
                appId = _config.ActiveAppId,
                appInstanceId = instanceId,
                platformVersion = SystemInfo.operatingSystem ?? "Unity",
                appVersion = Application.version ?? "1.0.0",
                languageCode = langCode,
                countryCode = "TR",
                sdkVersion = "22.0.0"
            };

            byte[] raw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(raw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;

                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    _lastFetchTime = Time.unscaledTime;
                    string responseText = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                    string state = ParseResponseState(responseText);
                    Dictionary<string, string> entries = ParseEntries(responseText);

                    if (entries != null && entries.Count > 0)
                    {
                        UpdateDecisionRuntime.ApplyEntries(entries);
                        Debug.Log($"[OurWorld Update] Remote Config fetched ({entries.Count} keys, state={state}, build={AppVersionCode.Current}).");
                        EvaluateAndDisplay();
                    }
                    else if (string.Equals(state, "NO_CHANGE", StringComparison.OrdinalIgnoreCase))
                    {
                        // Server confirmed nothing changed — keep previously applied entries.
                        if (UpdateDecisionRuntime.HasAppliedEntries)
                        {
                            EvaluateAndDisplay();
                        }
                    }
                    else
                    {
                        // NO_TEMPLATE / EMPTY_CONFIG -> clear any previous maintenance/force gate
                        Debug.Log($"[OurWorld Update] Remote Config empty (state={state}).");
                        UpdateDecisionRuntime.Clear();
                        AppUpdateOverlay.Hide();
                    }
                }
                else
                {
                    Debug.LogWarning($"[OurWorld Update] Remote Config fetch failed: {req.responseCode} {req.error}");
                }
            }

            _fetching = false;
            HasCompletedInitialCheck = true;
        }

        private void EvaluateAndDisplay()
        {
            int currentBuild = AppVersionCode.Current;
            string lang = LocalizationService.Instance != null ? LocalizationService.Instance.CurrentLanguage : "tr";
            UpdateInfo info = UpdateDecisionRuntime.BuildUpdateInfo(currentBuild, lang);

            if (info == null)
            {
                AppUpdateOverlay.Hide();
                return;
            }

            if (!info.IsMaintenance && !info.ForceUpdate && info.LatestVersionCode == _dismissedSoftVersion)
            {
                return;
            }

            AppUpdateOverlay.Show(
                info,
                onSoftDismissed: () =>
                {
                    _dismissedSoftVersion = info.LatestVersionCode;
                },
                onRetryMaintenance: () =>
                {
                    CheckForUpdates(forceNetwork: true);
                });
        }

        public static string ParseResponseState(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            Match m = Regex.Match(json, "\"state\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        /// <summary>
        /// String-aware JSON parser for Firebase Remote Config's `"entries": { "key": "value", ... }` object.
        /// Handles braces inside string values and `\uXXXX` unicode escapes (Turkish characters).
        /// </summary>
        public static Dictionary<string, string> ParseEntries(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;

            Match header = Regex.Match(json, "\"entries\"\\s*:\\s*\\{", RegexOptions.CultureInvariant);
            if (!header.Success) return null;

            int idx = header.Index + header.Length;
            int len = json.Length;
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.Ordinal);

            while (idx < len)
            {
                SkipWhitespace(json, ref idx);
                if (idx >= len || json[idx] == '}') break;

                if (json[idx] == ',')
                {
                    idx++;
                    continue;
                }

                if (json[idx] != '"') break;
                string key = ReadJsonString(json, ref idx);
                if (key == null) break;

                SkipWhitespace(json, ref idx);
                if (idx >= len || json[idx] != ':') break;
                idx++; // skip ':'

                SkipWhitespace(json, ref idx);
                if (idx >= len) break;

                if (json[idx] == '"')
                {
                    string val = ReadJsonString(json, ref idx);
                    if (val != null) dict[key] = val;
                }
                else
                {
                    // Defensive handling for raw primitives (numbers / booleans / null)
                    int start = idx;
                    while (idx < len && json[idx] != ',' && json[idx] != '}' && !char.IsWhiteSpace(json[idx]))
                    {
                        idx++;
                    }
                    string rawVal = json.Substring(start, idx - start);
                    if (!string.Equals(rawVal, "null", StringComparison.OrdinalIgnoreCase))
                    {
                        dict[key] = rawVal;
                    }
                }
            }

            return dict;
        }

        private static void SkipWhitespace(string s, ref int idx)
        {
            while (idx < s.Length && char.IsWhiteSpace(s[idx])) idx++;
        }

        private static string ReadJsonString(string s, ref int idx)
        {
            if (idx >= s.Length || s[idx] != '"') return null;
            idx++; // skip opening quote

            StringBuilder sb = new StringBuilder();
            while (idx < s.Length)
            {
                char c = s[idx++];
                if (c == '"')
                {
                    return sb.ToString();
                }

                if (c == '\\' && idx < s.Length)
                {
                    char esc = s[idx++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (idx + 4 <= s.Length &&
                                int.TryParse(s.Substring(idx, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codeUnit))
                            {
                                sb.Append((char)codeUnit);
                                idx += 4;
                            }
                            break;
                        default:
                            sb.Append(esc);
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            return null;
        }

        private void LoadConfig()
        {
            TextAsset asset = Resources.Load<TextAsset>("FirebaseConfig");
            if (asset != null)
            {
                try
                {
                    _config = JsonUtility.FromJson<FirebaseConfig>(asset.text);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[OurWorld Update] FirebaseConfig.json invalid: {e.Message}");
                }
            }

            if (_config == null ||
                string.IsNullOrWhiteSpace(_config.projectId) ||
                string.IsNullOrWhiteSpace(_config.ActiveApiKey) ||
                string.IsNullOrWhiteSpace(_config.ActiveAppId))
            {
                TryLoadConfigFromPlistFallback();
            }
        }

        private void TryLoadConfigFromPlistFallback()
        {
            string[] candidates =
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "GoogleService-Info.plist")),
                Path.Combine(Application.streamingAssetsPath, "GoogleService-Info.plist")
            };

            foreach (string path in candidates)
            {
                if (!File.Exists(path)) continue;
                try
                {
                    string plist = File.ReadAllText(path);
                    string projectId = ReadPlistString(plist, "PROJECT_ID");
                    string apiKey = ReadPlistString(plist, "API_KEY");
                    string appId = ReadPlistString(plist, "GOOGLE_APP_ID");
                    if (!string.IsNullOrWhiteSpace(projectId) &&
                        !string.IsNullOrWhiteSpace(apiKey) &&
                        !string.IsNullOrWhiteSpace(appId))
                    {
                        _config = new FirebaseConfig
                        {
                            projectId = projectId,
                            apiKey = apiKey,
                            iosApiKey = apiKey,
                            iosAppId = appId
                        };
                        return;
                    }
                }
                catch
                {
                    // Ignore unreadable fallback
                }
            }
        }

        private static string ReadPlistString(string plist, string key)
        {
            Match m = Regex.Match(
                plist,
                $"<key>{Regex.Escape(key)}</key>\\s*<string>([^<]*)</string>",
                RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
    }
}
