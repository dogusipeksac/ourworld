using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Guarantees that performance benchmark code under Assets/GRIDROAM/Scripts/Perf
    /// never leaks into store release builds (Android AAB / iOS IPA).
    /// </summary>
    public sealed class PerfGuardEditTests
    {
        private const string PerfScriptsDir = "Assets/GRIDROAM/Scripts/Perf";

        [Test]
        public void AllPerfScripts_StartWithConditionalPerfGuard_AndEndWithEndif()
        {
            Assert.That(Directory.Exists(PerfScriptsDir), Is.True, $"Expected directory '{PerfScriptsDir}' to exist.");

            string[] csFiles = Directory.GetFiles(PerfScriptsDir, "*.cs", SearchOption.AllDirectories);
            Assert.That(csFiles.Length, Is.GreaterThan(0), $"Expected at least one .cs file under '{PerfScriptsDir}'.");

            foreach (string filePath in csFiles)
            {
                string[] lines = File.ReadAllLines(filePath);
                string firstMeaningful = FindFirstMeaningfulLine(lines);
                string lastMeaningful = FindLastMeaningfulLine(lines);

                bool validGuard =
                    string.Equals(firstMeaningful, "#if OURWORLD_PERF", StringComparison.Ordinal) ||
                    string.Equals(firstMeaningful, "#if OURWORLD_PERF || UNITY_EDITOR", StringComparison.Ordinal);

                Assert.That(
                    validGuard,
                    Is.True,
                    $"{filePath}: first meaningful line must be '#if OURWORLD_PERF' or '#if OURWORLD_PERF || UNITY_EDITOR', got '{firstMeaningful}'.");

                Assert.That(
                    string.Equals(lastMeaningful, "#endif", StringComparison.Ordinal),
                    Is.True,
                    $"{filePath}: last meaningful line must be '#endif', got '{lastMeaningful}'.");
            }
        }

        [Test]
        public void StorePlayerSettings_DoNotDefine_OURWORLD_PERF()
        {
            NamedBuildTarget[] storeTargets = { NamedBuildTarget.Android, NamedBuildTarget.iOS };
            foreach (NamedBuildTarget target in storeTargets)
            {
                string defines = PlayerSettings.GetScriptingDefineSymbols(target) ?? string.Empty;
                string[] symbols = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .ToArray();

                Assert.That(
                    symbols.Contains("OURWORLD_PERF", StringComparer.Ordinal),
                    Is.False,
                    $"OURWORLD_PERF must never be saved in PlayerSettings scripting defines for {target.TargetName}; pass it only via BuildPlayerOptions.extraScriptingDefines.");
            }
        }

        private static string FindFirstMeaningfulLine(string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim().TrimStart('\uFEFF');
                if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }
                return trimmed;
            }
            return string.Empty;
        }

        private static string FindLastMeaningfulLine(string[] lines)
        {
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }
                return trimmed;
            }
            return string.Empty;
        }
    }
}
