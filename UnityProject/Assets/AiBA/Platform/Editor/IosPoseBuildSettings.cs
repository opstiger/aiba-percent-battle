using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace AiBA.Platform.Editor
{
    internal static class IosPoseBuildSettings
    {
        [PostProcessBuild]
        private static void LinkPoseFrameworks(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var framework = project.GetUnityFrameworkTargetGuid();
            project.AddFrameworkToProject(framework, "AVFoundation.framework", false);
            project.AddFrameworkToProject(framework, "Vision.framework", false);
            project.AddFrameworkToProject(framework, "CoreMedia.framework", false);
            project.WriteToFile(projectPath);

            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSCameraUsageDescription",
                "aiBA uses the front camera to recognize your shooting motion during play.");
            plist.root.SetString("AibaGitSha", GetGitShaWithDirtyMarker());
            plist.WriteToFile(plistPath);
        }

        private static string GetGitShaWithDirtyMarker()
        {
            string root = Directory.GetCurrentDirectory();
            while (!string.IsNullOrEmpty(root) &&
                   !Directory.Exists(Path.Combine(root, ".git")) &&
                   !File.Exists(Path.Combine(root, ".git")))
                root = Directory.GetParent(root)?.FullName;

            if (string.IsNullOrEmpty(root))
                throw new DirectoryNotFoundException("Could not locate the Git repository for the iOS build.");

            string sha = RunGit(root, "rev-parse --short HEAD").Trim();
            if (string.IsNullOrEmpty(sha))
                throw new InvalidOperationException("Git returned an empty commit SHA for the iOS build.");

            return string.IsNullOrWhiteSpace(RunGit(root, "status --porcelain")) ? sha : sha + "-dirty";
        }

        private static string RunGit(string root, string arguments)
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException("Git command failed: " + error);
                return output;
            }
        }
    }
}
