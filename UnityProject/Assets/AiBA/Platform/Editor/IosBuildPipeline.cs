using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Platform.Editor
{
    public static class IosBuildPipeline
    {
        private const string DefaultOutputDir = "Builds/iOS";
        private const string DefaultBootScenePath = "Assets/AiBA/Bootstrap/Boot.unity";
        private const string DefaultTrainingGymScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void EnsureDefaultSceneAndSettings()
        {
            PlayerSettings.companyName = "aiBA";
            PlayerSettings.productName = "aiBA Basketball";
            if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
                PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.aiba.basketball.dev");
            if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.buildNumber))
                PlayerSettings.iOS.buildNumber = "12";
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AiBA/Content/AppIcon_1024.png");
            if (appIcon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Any);
            }
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1); // ARM64
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Never persist Apple Team ID or provisioning profile into ProjectSettings.
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.iOS.appleDeveloperTeamID = string.Empty;
            PlayerSettings.iOS.iOSManualProvisioningProfileID = string.Empty;

            if (!File.Exists(DefaultBootScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DefaultBootScenePath) ?? "Assets/AiBA/Bootstrap");
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, DefaultBootScenePath);
                AssetDatabase.Refresh();
            }

            string activeScene = File.Exists(DefaultTrainingGymScenePath)
                ? DefaultTrainingGymScenePath
                : DefaultBootScenePath;

            var buildScenes = new[]
            {
                new EditorBuildSettingsScene(activeScene, true)
            };
            EditorBuildSettings.scenes = buildScenes;
            AssetDatabase.SaveAssets();
        }

        public static void ExportXcodeProject()
        {
            EnsureDefaultSceneAndSettings();

            string outputDir = GetArgValue("-aibaOutputDir") ?? DefaultOutputDir;
            string fullOutputPath = Path.GetFullPath(outputDir);
            Directory.CreateDirectory(fullOutputPath);

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && File.Exists(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = fullOutputPath,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            Debug.Log($"[AiBA][IOS-01] Exporting Xcode project to {fullOutputPath} with scenes: {string.Join(", ", scenes)}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[AiBA][IOS-01] iOS Xcode export failed: {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings})");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"[AiBA][IOS-01] iOS Xcode export succeeded in {summary.totalTime.TotalSeconds:F1}s -> {fullOutputPath}");
        }

        public static void ExportXcodeSimulatorProject()
        {
            EnsureDefaultSceneAndSettings();
            var prevSdk = PlayerSettings.iOS.sdkVersion;
            try
            {
                PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
                PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1); // ARM64 -> Development_simarm64_managed
                string outputDir = GetArgValue("-aibaOutputDir") ?? "Builds/NightSprint-iOS-Sim";
                string fullOutputPath = Path.GetFullPath(outputDir);
                Directory.CreateDirectory(fullOutputPath);

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled && File.Exists(s.path))
                    .Select(s => s.path)
                    .ToArray();
                if (scenes.Length == 0)
                    throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");

                bool release = GetArgValue("-aibaRelease") == "1";
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = fullOutputPath,
                    target = BuildTarget.iOS,
                    options = release ? BuildOptions.None : BuildOptions.Development
                };

                Debug.Log($"[AiBA][IOS-SIM] Exporting {(release ? "Release" : "Development")} simulator project to {fullOutputPath}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"[AiBA][IOS-SIM] Simulator export failed: {summary.result} (errors={summary.totalErrors})");
                    EditorApplication.Exit(1);
                    return;
                }
                Debug.Log($"[AiBA][IOS-SIM] Simulator export succeeded in {summary.totalTime.TotalSeconds:F1}s -> {fullOutputPath}");
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = prevSdk;
                AssetDatabase.SaveAssets();
            }
        }

        private static string GetArgValue(string name)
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
