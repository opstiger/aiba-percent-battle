using System.IO;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Rule #0 visual parity capture for WebParityHudRenderer:
    /// Captures live PlayMode portrait screenshots (430x932, muted) of In-Game HUD
    /// in flagship theater90s venue for Rack Rush & Percent Battle.
    /// </summary>
    [InitializeOnLoad]
    public static class WebParityHudCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutDirRel = "../../artifacts/web-parity-hud";

        private static int step;
        private static double nextAt;

        public static void Run()
        {
            AudioListener.volume = 0f;
            step = 0;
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
            step = 1;
            nextAt = EditorApplication.timeSinceStartup + 1.5;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < nextAt) return;
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, OutDirRel));
            Directory.CreateDirectory(outDir);

            var driver = Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var venues = Object.FindFirstObjectByType<VenuePresetManager>();
            var boot = Object.FindFirstObjectByType<BootShotIntroController>();
            if (boot != null && boot.IsRunning) boot.SkipIntro();

            if (step == 1)
            {
                if (venues != null) venues.ApplyVenue(VenuePresetKind.Theater90s);
                if (driver != null)
                {
                    driver.SelectMode(GameModeKind.RackRushClassic);
                    driver.StartInteractiveRun();
                }
                step = 2;
                nextAt = EditorApplication.timeSinceStartup + 1.2;
                return;
            }

            if (step == 2)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "01_ingame_rackrush_hud.png"));
                step = 3;
                nextAt = EditorApplication.timeSinceStartup + 1.2;
                return;
            }

            if (step == 3)
            {
                if (driver != null)
                {
                    driver.QuitToMenu();
                    driver.SelectMode(GameModeKind.PercentBattle);
                    driver.StartInteractiveRun();
                }
                step = 4;
                nextAt = EditorApplication.timeSinceStartup + 1.2;
                return;
            }

            if (step == 4)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "02_ingame_battle_hud.png"));
                step = 5;
                nextAt = EditorApplication.timeSinceStartup + 1.2;
                return;
            }

            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }
}
