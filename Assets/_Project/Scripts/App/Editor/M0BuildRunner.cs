using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lanefront.App.Editor
{
    /// <summary>Command-line and menu build helper for Android APK generation.</summary>
    public static class M0BuildRunner
    {
        const string DefaultApkPath = "Builds/ARRoyale-M0.apk";
        const string AppIconPath = "Assets/_Project/Art/Icons/AppIcon_1024.png";

        /// <summary>Builds an Android APK from the currently enabled scenes in EditorBuildSettings.</summary>
        [MenuItem("Lanefront/Build Android APK")]
        public static void BuildAndroid()
        {
            EnsureAppIconsConfigured();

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

        static void EnsureAppIconsConfigured()
        {
            AssetDatabase.ImportAsset(AppIconPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(AppIconPath) as TextureImporter;
            if (importer != null && (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None || !importer.alphaIsTransparency))
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (iconTex == null)
            {
                Debug.LogWarning($"[M0BuildRunner] App icon texture missing at {AppIconPath}");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);

            PlatformIconKind[] kinds = PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android);
            for (int k = 0; k < kinds.Length; k++)
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kinds[k]);
                for (int i = 0; i < icons.Length; i++)
                {
                    if (icons[i].maxLayerCount >= 2)
                    {
                        icons[i].SetTextures(iconTex, iconTex);
                    }
                    else
                    {
                        icons[i].SetTextures(iconTex);
                    }
                }

                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kinds[k], icons);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[M0BuildRunner] Configured Default + {kinds.Length} Android icon kinds from {AppIconPath}");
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
