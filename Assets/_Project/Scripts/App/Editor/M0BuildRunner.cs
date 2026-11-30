using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Command-line and menu build helper for Android APK generation.</summary>
    public static class M0BuildRunner
    {
        const string DefaultApkPath = "Builds/LanefrontAR-M0.apk";

        /// <summary>Builds an Android APK from the currently enabled scenes in EditorBuildSettings.</summary>
        [MenuItem("Lanefront/Build Android APK")]
        public static void BuildAndroid()
        {
            string outputPath = GetCommandLineArg("-buildOutput") ?? DefaultApkPath;
            string fullOutput = Path.GetFullPath(outputPath);
            string dir = Path.GetDirectoryName(fullOutput);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            EditorBuildSettingsScene[] enabledScenes = EditorBuildSettings.scenes;
            var sceneList = new System.Collections.Generic.List<string>(enabledScenes.Length);
            for (int i = 0; i < enabledScenes.Length; i++)
            {
                if (enabledScenes[i].enabled)
                {
                    sceneList.Add(enabledScenes[i].path);
                }
            }

            if (sceneList.Count == 0)
            {
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");
            }

            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = sceneList.ToArray(),
                locationPathName = fullOutput,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log($"[M0BuildRunner] Build {summary.result}: {summary.outputPath} ({summary.totalSize} bytes, {summary.totalTime.TotalSeconds:F1}s, errors: {summary.totalErrors})");
            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"Android build failed with result {summary.result} ({summary.totalErrors} errors).");
            }
        }

        static string GetCommandLineArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
