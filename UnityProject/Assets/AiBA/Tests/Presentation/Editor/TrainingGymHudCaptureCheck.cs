using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>Captures the actual TrainingGym start HUD with the game muted for before/after review.</summary>
    [InitializeOnLoad]
    public static class TrainingGymHudCaptureCheck
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputPath = "../../artifacts/lastshot-hud/baseline-start-menu.png";
        private static double captureAt;
        private static bool captureQueued;
        private static bool exitQueued;

        public static void Run()
        {
            AudioListener.volume = 0f;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            Screen.SetResolution(430, 932, false);
            captureAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!captureQueued && EditorApplication.timeSinceStartup >= captureAt)
            {
                captureQueued = true;
                string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, OutputPath));
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                ScreenCapture.CaptureScreenshot(fullPath);
                Debug.Log($"[AiBA][HUD-CAPTURE] queued {fullPath}");
                captureAt = EditorApplication.timeSinceStartup + 2.0;
                return;
            }

            if (captureQueued && !exitQueued && EditorApplication.timeSinceStartup >= captureAt)
            {
                exitQueued = true;
                EditorApplication.update -= Tick;
                string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, OutputPath));
                bool captured = File.Exists(fullPath) && new FileInfo(fullPath).Length > 2048;
                Debug.Log(captured
                    ? $"[AiBA][HUD-CAPTURE] PASS {fullPath} ({new FileInfo(fullPath).Length} bytes)"
                    : $"[AiBA][HUD-CAPTURE] FAIL screenshot was not written: {fullPath}");
                EditorApplication.Exit(captured ? 0 : 1);
            }
        }
    }
}
