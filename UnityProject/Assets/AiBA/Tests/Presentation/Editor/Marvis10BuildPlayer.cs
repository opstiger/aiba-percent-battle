// MARVIS-10 evidence build entry: builds a macOS standalone player that the runtime probe drives.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    public static class Marvis10BuildPlayer
    {
        public static void Build()
        {
            var root = Environment.GetEnvironmentVariable("MARVIS10_OUT");
            if (string.IsNullOrEmpty(root))
                root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/marvis/MARVIS-10"));

            var buildDir = Path.Combine(root, "build");
            Directory.CreateDirectory(buildDir);
            var appPath = Path.Combine(buildDir, "Marvis10Probe.app");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/AiBA/Content/Scenes/TrainingGym.unity" },
                locationPathName = appPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[marvis10] build result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} size={summary.totalSize} path={summary.outputPath}");
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 5);
        }
    }
}
