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
            plist.WriteToFile(plistPath);
        }
    }
}
