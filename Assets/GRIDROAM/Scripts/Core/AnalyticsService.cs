using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace OurWorld.Core
{
    /// <summary>
    /// Thin Firebase Analytics bridge (same native-bridge style as <see cref="CrashlyticsService"/>, no Unity SDK):
    /// - Android: com.google.firebase.analytics.FirebaseAnalytics (Gradle BoM, see Plugins/Android/*.gradle).
    /// - iOS: FIRAnalytics via Assets/Plugins/iOS/OurWorldAnalytics.mm (FirebaseAnalytics SPM product).
    /// - Editor / other: logged to the console only when <see cref="VerboseInEditor"/> is on.
    /// Advertising ID collection & ad personalization are disabled at build time (manifest / Info.plist).
    /// Parameter values: string (max 100 chars), long or double. Event/param names: [a-z0-9_], max 40 chars.
    /// </summary>
    public static class AnalyticsService
    {
        public static bool VerboseInEditor = true;

        private static bool _initialized;
        private static bool _available;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void OurWorld_AnalyticsInit();
        [DllImport("__Internal")] private static extern void OurWorld_AnalyticsLogEvent(string name, string paramsJson);
        [DllImport("__Internal")] private static extern void OurWorld_AnalyticsSetUserProperty(string name, string value);
#elif UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _fa;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => Initialize();

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AnalyticsInit();
                _available = true;
#elif UNITY_ANDROID && !UNITY_EDITOR
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass cls = new AndroidJavaClass("com.google.firebase.analytics.FirebaseAnalytics"))
                {
                    _fa = cls.CallStatic<AndroidJavaObject>("getInstance", activity);
                    _fa?.Call("setAnalyticsCollectionEnabled", true);
                    _available = _fa != null;
                }
#else
                _available = false;
#endif
            }
            catch (Exception e)
            {
                _available = false;
                Debug.LogWarning("[Analytics] Native Firebase Analytics unavailable: " + e.Message);
            }
        }

        public static void LogEvent(string name, params (string key, object value)[] parameters)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (!_initialized) Initialize();
            name = Sanitize(name);
#if UNITY_EDITOR
            if (VerboseInEditor) Debug.Log("[Analytics] " + name + " " + ToJson(parameters));
#endif
            if (!_available) return;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AnalyticsLogEvent(name, ToJson(parameters));
#elif UNITY_ANDROID && !UNITY_EDITOR
                using (AndroidJavaObject bundle = new AndroidJavaObject("android.os.Bundle"))
                {
                    if (parameters != null)
                    {
                        foreach ((string key, object value) p in parameters)
                        {
                            string k = Sanitize(p.key);
                            switch (p.value)
                            {
                                case null: break;
                                case int i: bundle.Call("putLong", k, (long)i); break;
                                case long l: bundle.Call("putLong", k, l); break;
                                case float f: bundle.Call("putDouble", k, (double)f); break;
                                case double d: bundle.Call("putDouble", k, d); break;
                                case bool b: bundle.Call("putLong", k, b ? 1L : 0L); break;
                                default: bundle.Call("putString", k, Clip(p.value.ToString())); break;
                            }
                        }
                    }
                    _fa.Call("logEvent", name, bundle);
                }
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Analytics] logEvent failed: " + e.Message);
            }
        }

        /// <summary>GA4 standard screen_view (feeds the Firebase "Pages and screens" report incl. engagement time).</summary>
        public static void LogScreenView(string screenName, string screenClass)
        {
            LogEvent("screen_view", ("screen_name", screenName), ("screen_class", screenClass));
        }

        public static void SetUserProperty(string name, string value)
        {
            if (!_available) return;
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                OurWorld_AnalyticsSetUserProperty(Sanitize(name), Clip(value, 36));
#elif UNITY_ANDROID && !UNITY_EDITOR
                _fa.Call("setUserProperty", Sanitize(name), Clip(value, 36));
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Analytics] setUserProperty failed: " + e.Message);
            }
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "unknown";
            StringBuilder sb = new StringBuilder(Math.Min(40, s.Length));
            foreach (char c in s.ToLowerInvariant())
            {
                if (sb.Length >= 40) break;
                sb.Append((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' ? c : '_');
            }
            if (sb.Length == 0 || !char.IsLetter(sb[0])) sb.Insert(0, 'e');
            return sb.ToString();
        }

        private static string Clip(string s, int max = 100) => s == null ? string.Empty : (s.Length <= max ? s : s.Substring(0, max));

        private static string ToJson((string key, object value)[] parameters)
        {
            StringBuilder sb = new StringBuilder("{");
            bool first = true;
            if (parameters != null)
            {
                foreach ((string key, object value) p in parameters)
                {
                    if (p.value == null) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('"').Append(Sanitize(p.key)).Append("\":");
                    switch (p.value)
                    {
                        case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                        case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                        case float f: sb.Append(f.ToString("0.###", CultureInfo.InvariantCulture)); break;
                        case double d: sb.Append(d.ToString("0.###", CultureInfo.InvariantCulture)); break;
                        case bool b: sb.Append(b ? "1" : "0"); break;
                        default: sb.Append('"').Append(Escape(Clip(p.value.ToString()))).Append('"'); break;
                    }
                }
            }
            return sb.Append('}').ToString();
        }

        private static string Escape(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length + 4);
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
