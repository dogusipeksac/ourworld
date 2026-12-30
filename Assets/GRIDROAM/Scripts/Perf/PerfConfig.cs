#if OURWORLD_PERF || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Perf
{
    public sealed class PerfConfig
    {
        public static readonly string[] AllScenarioNames =
        {
            "idle",
            "walk",
            "drive",
            "views",
            "night_rain",
            "sport",
            "ui",
            "teleport",
            "soak"
        };

        public bool Enabled;
        public string RawScenarios = string.Empty;
        public string[] Scenarios = Array.Empty<string>();
        public string TierArg = "auto";
        public GraphicsTier? TierOverride;
        public bool GovernorEnabled = true;
        public int Seed = 1;
        public float DurationScale = 1f;
        public bool ProfileScripts;
        public string Source = "none";
        public bool LaunchedByEditorBot;

        public static bool TryParseFromEnvironment(out PerfConfig config)
        {
            config = new PerfConfig();
            string[] cmdArgs = Environment.GetCommandLineArgs();
            if (TryParseTokenArray(cmdArgs, "cmdline", config))
            {
                return true;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            string intentExtra = ReadAndroidUnityIntentExtra();
            if (!string.IsNullOrWhiteSpace(intentExtra))
            {
                string[] intentTokens = SplitCommandLine(intentExtra);
                if (TryParseTokenArray(intentTokens, "android_intent", config))
                {
                    return true;
                }
            }
#endif

            config.Enabled = false;
            return false;
        }

        public static PerfConfig CreateForEditor(
            string scenariosCsv,
            string tierArg,
            string governorArg,
            int seed,
            float durationScale = 1f,
            bool profileScripts = false)
        {
            PerfConfig cfg = new PerfConfig
            {
                Enabled = true,
                Source = "editor_bot",
                LaunchedByEditorBot = true,
                Seed = seed,
                DurationScale = Mathf.Clamp(durationScale, 0.05f, 4f),
                ProfileScripts = profileScripts
            };
            ApplyScenarios(cfg, string.IsNullOrWhiteSpace(scenariosCsv) ? "idle" : scenariosCsv);
            ApplyTier(cfg, tierArg);
            ApplyGovernor(cfg, governorArg);
            return cfg;
        }

        public static bool IsEditorPerfrunBotActive()
        {
            string[] cmdArgs = Environment.GetCommandLineArgs();
            for (int i = 0; i < cmdArgs.Length - 1; i++)
            {
                if (string.Equals(cmdArgs[i], "-botMode", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(cmdArgs[i + 1], "perfrun", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryParseTokenArray(string[] tokens, string source, PerfConfig cfg)
        {
            if (tokens == null || tokens.Length == 0) return false;

            string perfVal = null;
            string tierVal = "auto";
            string govVal = "on";
            int seedVal = 1;
            float scaleVal = 1f;
            bool profileScriptsVal = false;

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                if (string.IsNullOrEmpty(tok)) continue;

                if (string.Equals(tok, "-perf", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    perfVal = tokens[++i];
                }
                else if (string.Equals(tok, "-perfTier", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    tierVal = tokens[++i];
                }
                else if (string.Equals(tok, "-perfGovernor", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    govVal = tokens[++i];
                }
                else if (string.Equals(tok, "-perfSeed", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    if (int.TryParse(tokens[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedSeed))
                    {
                        seedVal = parsedSeed;
                    }
                }
                else if (string.Equals(tok, "-perfDurationScale", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    if (float.TryParse(tokens[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedScale))
                    {
                        scaleVal = Mathf.Clamp(parsedScale, 0.05f, 4f);
                    }
                }
                else if (string.Equals(tok, "-perfScripts", StringComparison.OrdinalIgnoreCase) && i + 1 < tokens.Length)
                {
                    profileScriptsVal = ParseBoolFlag(tokens[++i]);
                }
            }

            if (string.IsNullOrWhiteSpace(perfVal)) return false;

            cfg.Enabled = true;
            cfg.Source = source;
            cfg.Seed = seedVal;
            cfg.DurationScale = scaleVal;
            cfg.ProfileScripts = profileScriptsVal;
            ApplyScenarios(cfg, perfVal);
            ApplyTier(cfg, tierVal);
            ApplyGovernor(cfg, govVal);
            return cfg.Scenarios.Length > 0;
        }

        private static void ApplyScenarios(PerfConfig cfg, string csv)
        {
            cfg.RawScenarios = csv.Trim();
            List<string> list = new List<string>(10);
            string[] parts = csv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string item = parts[i].Trim().ToLowerInvariant();
                if (item.Length == 0) continue;
                if (item == "all")
                {
                    for (int j = 0; j < AllScenarioNames.Length; j++)
                    {
                        if (!list.Contains(AllScenarioNames[j])) list.Add(AllScenarioNames[j]);
                    }
                }
                else
                {
                    if (!list.Contains(item)) list.Add(item);
                }
            }
            cfg.Scenarios = list.ToArray();
        }

        private static void ApplyTier(PerfConfig cfg, string tierArg)
        {
            string trimmed = string.IsNullOrWhiteSpace(tierArg) ? "auto" : tierArg.Trim();
            cfg.TierArg = trimmed;
            if (string.Equals(trimmed, "auto", StringComparison.OrdinalIgnoreCase))
            {
                cfg.TierOverride = null;
            }
            else if (Enum.TryParse(trimmed, ignoreCase: true, out GraphicsTier parsed))
            {
                cfg.TierOverride = parsed;
            }
            else
            {
                cfg.TierArg = "auto";
                cfg.TierOverride = null;
            }
        }

        public static bool ParseBoolFlag(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string t = raw.Trim();
            return t == "1"
                || string.Equals(t, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(t, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(t, "yes", StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplyGovernor(PerfConfig cfg, string govArg)
        {
            if (string.Equals(govArg?.Trim(), "off", StringComparison.OrdinalIgnoreCase))
            {
                cfg.GovernorEnabled = false;
            }
            else
            {
                cfg.GovernorEnabled = true;
            }
        }

        public static string[] SplitCommandLine(string input)
        {
            List<string> result = new List<string>(12);
            if (string.IsNullOrEmpty(input)) return Array.Empty<string>();

            int i = 0;
            int n = input.Length;
            while (i < n)
            {
                while (i < n && char.IsWhiteSpace(input[i])) i++;
                if (i >= n) break;

                bool quoted = input[i] == '"' || input[i] == '\'';
                char quoteChar = quoted ? input[i++] : '\0';
                int start = i;
                while (i < n && (quoted ? input[i] != quoteChar : !char.IsWhiteSpace(input[i])))
                {
                    i++;
                }

                if (i > start)
                {
                    result.Add(input.Substring(start, i - start));
                }
                if (quoted && i < n && input[i] == quoteChar) i++;
            }

            return result.ToArray();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static string ReadAndroidUnityIntentExtra()
        {
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return null;
                    using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
                    {
                        if (intent == null) return null;
                        return intent.Call<string>("getStringExtra", "unity");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PERF] Failed reading Android intent extra 'unity': " + ex.Message);
                return null;
            }
        }
#endif
    }
}
#endif
