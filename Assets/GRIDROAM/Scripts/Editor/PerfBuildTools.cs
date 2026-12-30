using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Headless batchmode builders for Android performance benchmark APKs.
    /// Produces ARM64 IL2CPP debug-signed APKs with OURWORLD_PERF defined strictly via
    /// BuildPlayerOptions.extraScriptingDefines so store builds never include perf bot code.
    /// Restores every modified PlayerSettings / EditorUserBuildSettings value after building.
    /// </summary>
    public static class PerfBuildTools
    {
        private const string AndroidBuildDir = "Builds/Android";
        private const string PerfApkPath = "Builds/Android/OurWorld_Perf.apk";
        private const string PerfDevApkPath = "Builds/Android/OurWorld_PerfDev.apk";
        private const string PerfDefineSymbol = "OURWORLD_PERF";

        public static void BuildPerfApkBatchmode()
        {
            BuildPerfApkInternal(
                outputPath: PerfApkPath,
                buildOptions: BuildOptions.None,
                label: "Android Perf APK (Release + OURWORLD_PERF)");
        }

        public static void BuildPerfDevApkBatchmode()
        {
            BuildPerfApkInternal(
                outputPath: PerfDevApkPath,
                buildOptions: BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.AllowDebugging,
                label: "Android Perf Dev APK (Development + Profiler + OURWORLD_PERF)");
        }

        private static void BuildPerfApkInternal(string outputPath, BuildOptions buildOptions, string label)
        {
            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError($"[PerfBuildTools] No enabled scenes found for {label}.");
                EditorApplication.Exit(1);
                return;
            }

            bool prevBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            AndroidBuildSystem prevBuildSystem = EditorUserBuildSettings.androidBuildSystem;
            ScriptingImplementation prevBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            AndroidArchitecture prevArch = PlayerSettings.Android.targetArchitectures;
            bool prevUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            string prevKeystoreName = PlayerSettings.Android.keystoreName;
            string prevKeyaliasName = PlayerSettings.Android.keyaliasName;

            bool succeeded = false;
            try
            {
                Directory.CreateDirectory(AndroidBuildDir);

                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.useCustomKeystore = false;

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    options = buildOptions,
                    extraScriptingDefines = new[] { PerfDefineSymbol }
                };

                Debug.Log($"[PerfBuildTools] Starting {label} -> {outputPath} (scenes={scenes.Length}, defines={PerfDefineSymbol})");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    Debug.Log($"[PerfBuildTools] {label} succeeded: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB)");
                    succeeded = true;
                }
                else
                {
                    Debug.LogError($"[PerfBuildTools] {label} finished with result: {summary.result} (errors={summary.totalErrors})");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PerfBuildTools] {label} threw an exception: {ex}");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = prevBuildAppBundle;
                EditorUserBuildSettings.androidBuildSystem = prevBuildSystem;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, prevBackend);
                PlayerSettings.Android.targetArchitectures = prevArch;
                PlayerSettings.Android.useCustomKeystore = prevUseCustomKeystore;
                PlayerSettings.Android.keystoreName = prevKeystoreName;
                PlayerSettings.Android.keyaliasName = prevKeyaliasName;
            }

            EditorApplication.Exit(succeeded ? 0 : 1);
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
    }
}
