#if UNITY_EDITOR
using System.IO;
using OurWorld.Core;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Editor menu items &amp; automated PlayMode runner for <see cref="GeneralGameplayBot"/>:
    /// - Menu: GRIDROAM/Debug/Toggle Live General Gameplay Bot (F9)
    /// - Menu: GRIDROAM/Debug/Run General Gameplay Bot &amp; Logic Audit
    /// - File trigger: touching Logs/.run_general_bot automatically launches a non-destructive audit run
    ///   (with SaveManager.SuppressPersistence = true) and writes Logs/GeneralGameplayBotReport.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class GeneralGameplayBotRunner
    {
        private const string SessionAuditFlag = "GeneralGameplayBotRunner.RunAudit";
        private const string MainScenePath = "Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity";
        private const string TriggerFileRelPath = "Logs/.run_general_bot";
        private const string ReportFileRelPath = "Logs/GeneralGameplayBotReport.txt";

        private static bool _startedInThisPlaySession;
        private static double _nextTriggerPollTime;

        static GeneralGameplayBotRunner()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= PollFileTriggerInEditMode;
            EditorApplication.update += PollFileTriggerInEditMode;
            EditorApplication.delayCall += CheckFileTriggerOnLoad;
        }

        private static void PollFileTriggerInEditMode()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.timeSinceStartup < _nextTriggerPollTime) return;
            _nextTriggerPollTime = EditorApplication.timeSinceStartup + 1.5;
            CheckFileTriggerOnLoad();
        }

        [MenuItem("GRIDROAM/Debug/Toggle Live General Gameplay Bot (F9)")]
        public static void MenuToggleLiveBot()
        {
            if (!EditorApplication.isPlaying)
            {
                EnsureMainSceneOpenSafely();
                EditorApplication.EnterPlaymode();
                EditorApplication.delayCall += () =>
                {
                    if (EditorApplication.isPlaying) GeneralGameplayBot.ToggleLiveBot();
                };
                return;
            }
            GeneralGameplayBot.ToggleLiveBot();
        }

        [MenuItem("GRIDROAM/Debug/Run General Gameplay Bot & Logic Audit")]
        public static void RunGeneralAudit()
        {
            Application.runInBackground = true;
            SaveManager.SuppressPersistence = true;
            SessionState.SetBool(SessionAuditFlag, true);
            _startedInThisPlaySession = false;

            if (EditorApplication.isPlaying)
            {
                LaunchAuditInActivePlayMode();
                return;
            }

            EnsureMainSceneOpenSafely();
            EditorApplication.EnterPlaymode();
        }

        private static void CheckFileTriggerOnLoad()
        {
            string triggerPath = Path.Combine(Directory.GetCurrentDirectory(), TriggerFileRelPath);
            if (!File.Exists(triggerPath)) return;
            try { File.Delete(triggerPath); } catch { /* ignore */ }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunGeneralAudit;
                return;
            }
            RunGeneralAudit();
        }

        private static void EnsureMainSceneOpenSafely()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path == MainScenePath) return;
            if (active.isDirty)
            {
                EditorSceneManager.SaveOpenScenes();
            }
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                _startedInThisPlaySession = false;
                return;
            }

            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionAuditFlag, false))
            {
                LaunchAuditInActivePlayMode();
            }
        }

        private static void LaunchAuditInActivePlayMode()
        {
            if (_startedInThisPlaySession) return;
            _startedInThisPlaySession = true;
            SessionState.SetBool(SessionAuditFlag, false);
            Application.runInBackground = true;
            SaveManager.SuppressPersistence = true;

            GeneralGameplayBot bot = GeneralGameplayBot.EnsureInstance();
            bot.StartFullAuditTour(report =>
            {
                string outPath = Path.Combine(Directory.GetCurrentDirectory(), ReportFileRelPath);
                Directory.CreateDirectory(Path.GetDirectoryName(outPath) ?? "Logs");
                File.WriteAllText(outPath, report);
                Debug.Log("[GeneralBot] Audit report saved to: " + outPath);

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(bot.LogicViolationCount == 0 && bot.RuntimeErrorCount == 0 ? 0 : 2);
                }
                else
                {
                    EditorApplication.ExitPlaymode();
                }
            });
        }
    }
}
#endif
