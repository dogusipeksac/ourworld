#if OURWORLD_PERF || UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Perf
{
    /// <summary>
    /// In-game automated performance benchmark bot.
    /// Activated strictly by '-perf &lt;scenario[,scenario]&gt;' (command line or Android intent extra 'unity')
    /// or explicitly by GridroamBotPlaytest.Play_perfrun() in the Editor.
    /// Does nothing if '-perf' is absent. Never compiled into store builds.
    /// </summary>
    public sealed class PerfRunner : MonoBehaviour
    {
        public static PerfRunner Instance { get; private set; }

        private static float _bootStartRealtime;
        private static PerfConfig _earlyConfig;

        public bool IsRunning { get; private set; }
        public bool IsComplete { get; private set; }
        public PerfRunReport LastReport { get; private set; }
        public string LastOutputFileName { get; private set; } = string.Empty;
        public string LastOutputPath { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _bootStartRealtime = 0f;
            _earlyConfig = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBeforeSceneLoad()
        {
            _bootStartRealtime = Time.realtimeSinceStartup;
            if (PerfConfig.TryParseFromEnvironment(out PerfConfig cfg) && cfg.Enabled)
            {
                _earlyConfig = cfg;
                SaveManager.SuppressPersistence = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (PerfConfig.IsEditorPerfrunBotActive())
            {
                return;
            }

            PerfConfig cfg = _earlyConfig;
            if (cfg == null || !cfg.Enabled)
            {
                if (!PerfConfig.TryParseFromEnvironment(out cfg) || !cfg.Enabled)
                {
                    return;
                }
            }

            SaveManager.SuppressPersistence = true;
            Launch(cfg);
        }

        public static PerfRunner Launch(PerfConfig config)
        {
            if (config == null || !config.Enabled) return null;
            if (Instance != null)
            {
                Destroy(Instance.gameObject);
                Instance = null;
            }

            SaveManager.SuppressPersistence = true;
            GameObject go = new GameObject("OurWorld_PerfRunner");
            DontDestroyOnLoad(go);
            PerfRunner runner = go.AddComponent<PerfRunner>();
            runner.StartRun(config);
            return runner;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void StartRun(PerfConfig config)
        {
            IsRunning = true;
            IsComplete = false;
            StartCoroutine(RunRoutine(config));
        }

        private IEnumerator RunRoutine(PerfConfig config)
        {
            SaveManager.SuppressPersistence = true;
            PerfRunReport report = new PerfRunReport
            {
                TimestampUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                Config = config
            };

            Debug.Log($"[PERF] START scenarios={config.RawScenarios} tier={config.TierArg} governor={(config.GovernorEnabled ? "on" : "off")} seed={config.Seed} source={config.Source}");

            // 1. Wait for world bootstrap (PlayerModeController, InputHub, MainMenuController)
            float waitDeadline = Time.realtimeSinceStartup + 35f;
            while (Time.realtimeSinceStartup < waitDeadline)
            {
                if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                {
                    SaveManager.Instance.Data.hasSeenStoryIntro = true;
                }
                if (PlayerModeController.Instance != null &&
                    PlayerModeController.Instance.FootController != null &&
                    InputHub.Instance != null &&
                    MainMenuController.Instance != null)
                {
                    break;
                }
                yield return null;
            }

            // Wait a short beat for initial menu/scene settle
            float menuWaitEnd = Time.realtimeSinceStartup + 2.0f;
            while (Time.realtimeSinceStartup < menuWaitEnd)
            {
                PerfScenarios.DismissAllOverlays();
                yield return null;
            }
            report.BootToMenuSec = Mathf.Max(0f, Time.realtimeSinceStartup - _bootStartRealtime);

            // 2. Dismiss menus, news, update gates, and first-launch overlays
            PerfScenarios.DismissAllOverlays();
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
            {
                MainMenuController.Instance.ResumeOrEnterWorld();
            }

            float enterDeadline = Time.realtimeSinceStartup + 12f;
            while (MainMenuController.IsMenuActive && Time.realtimeSinceStartup < enterDeadline)
            {
                PerfScenarios.DismissAllOverlays();
                yield return null;
            }

            ThirdPersonCameraRig camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            PerfScenarios.PrepareCleanFreeRoam(PlayerModeController.Instance, InputHub.Instance, camRig);
            report.BootToPlayableSec = Mathf.Max(0f, Time.realtimeSinceStartup - _bootStartRealtime);

            // 3. Apply requested graphics tier and governor policy
            GraphicsProfileManager gfx = GraphicsProfileManager.Instance;
            if (gfx != null)
            {
                gfx.PerfApplyFixedProfile(config.TierOverride, disableGovernor: !config.GovernorEnabled);
            }

            // Pin default deterministic atmosphere (14:00, Clear)
            UnityEngine.Random.InitState(config.Seed);
            PerfScenarios.PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
            Time.timeScale = 1f;

            // Allow 1.5s settle after applying tier & entering world
            float settleEnd = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settleEnd)
            {
                PerfScenarios.DismissAllOverlays();
                yield return null;
            }

            // 4. Execute each scenario sequentially
            using (PerfFrameRecorder recorder = new PerfFrameRecorder(config.ProfileScripts))
            {
                for (int i = 0; i < config.Scenarios.Length; i++)
                {
                    string scenarioName = config.Scenarios[i];
                    Debug.Log($"[PERF] SCENARIO BEGIN {scenarioName} ({i + 1}/{config.Scenarios.Length})");
                    PerfScenarioResult result = new PerfScenarioResult();
                    yield return PerfScenarios.RunScenario(scenarioName, config, recorder, result);
                    report.Scenarios.Add(result);
                    string cpuInfo = result.CpuWorkMs.Available
                        ? $" cpuWorkAvg={result.CpuWorkMs.Avg:F2}ms cpuWorkP95={result.CpuWorkMs.P95:F2}ms waitAvg={result.WaitMs.Avg:F2}ms"
                        : string.Empty;
                    Debug.Log(
                        $"[PERF] SCENARIO END {scenarioName} valid={result.Valid} frames={result.FrameCount} " +
                        $"avg={result.AvgMs:F2}ms p95={result.P95Ms:F2}ms p99={result.P99Ms:F2}ms worst={result.WorstMs:F2}ms " +
                        $"1%low={result.OnePercentLowFps:F1}fps >50ms={result.FramesOver50Ms} >100ms={result.FramesOver100Ms}{cpuInfo}" +
                        (result.Valid ? string.Empty : " reason=" + result.InvalidReason));
                }
            }

            // 5. Write single JSON report to Application.persistentDataPath root (no spaces in filename)
            string fileName = BuildOutputFileName(config);
            string fullPath = Path.Combine(Application.persistentDataPath, fileName);
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                string json = PerfJsonReportWriter.Serialize(report);
                File.WriteAllText(fullPath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogError("[PERF] Failed writing report JSON to " + fullPath + ": " + ex);
            }

            LastReport = report;
            LastOutputFileName = fileName;
            LastOutputPath = fullPath;
            IsRunning = false;
            IsComplete = true;

            Debug.Log("[PERF] DONE " + fileName);
        }

        private static string BuildOutputFileName(PerfConfig config)
        {
            string scenPart = SanitizeToken(config.Scenarios.Length == 1 ? config.Scenarios[0] : "multi_" + config.Scenarios.Length);
            string tierPart = SanitizeToken(config.TierArg);
            string govPart = config.GovernorEnabled ? "on" : "off";
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            return $"perf_{scenPart}_{tierPart}_gov{govPart}_s{config.Seed}_{stamp}.json";
        }

        private static string SanitizeToken(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "default";
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length && sb.Length < 28; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    sb.Append(char.ToLowerInvariant(c));
                }
            }
            return sb.Length > 0 ? sb.ToString() : "default";
        }
    }
}
#endif
