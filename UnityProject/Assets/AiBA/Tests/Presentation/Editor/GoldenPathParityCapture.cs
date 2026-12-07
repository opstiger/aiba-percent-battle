using System;
using System.IO;
using System.Reflection;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Golden-Path Parity Capture (Curry #30 x Theater90s x Rack Rush Classic + Percent Battle QD-19 repro).
    /// Muted portrait 720x1280 PlayMode capture using SessionState survival across domain reload.
    /// Outputs to artifacts/golden-path-v25/ for independent review by Marvis & Codex.
    /// </summary>
    [InitializeOnLoad]
    public static class GoldenPathParityCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/golden-path-v25";
        private const string ActiveKey = "AiBA.GoldenPathCapture.Active";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";

        private static int step;
        private static double nextAt;

        static GoldenPathParityCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPrefKey, 1);
            PlayerPrefs.Save();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();

            var audioHost = new GameObject("GoldenPathAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            step = 1;
            nextAt = EditorApplication.timeSinceStartup + 1.4;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || step <= 0 || EditorApplication.timeSinceStartup < nextAt) return;

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));
            Directory.CreateDirectory(outDir);

            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var adapter = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>();
            var venues = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
            var boot = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var pausePanel = UnityEngine.Object.FindFirstObjectByType<AiBAPausePanelController>();
            if (boot != null && boot.IsRunning) boot.SkipIntro();

            switch (step)
            {
                case 1:
                    // Capture 01: 1:1 WebExactMainMenuDrawer
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "01_main_menu.png"));
                    step = 2;
                    nextAt = EditorApplication.timeSinceStartup + 1.0;
                    break;

                case 2:
                    // Switch to flagship Theater90s + Rack Rush Classic (Curry #30 default)
                    if (venues != null) venues.ApplyVenue(VenuePresetKind.Theater90s);
                    if (driver != null)
                    {
                        driver.SelectMode(GameModeKind.RackRushClassic);
                        driver.StartInteractiveRun();
                    }
                    step = 3;
                    nextAt = EditorApplication.timeSinceStartup + 1.2;
                    break;

                case 3:
                    // Capture 02: In-game idle (verify SDF power arc is 100% hidden when idle)
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "02_ingame_idle.png"));
                    step = 4;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 4:
                    // Pause Rack Rush Classic
                    adapter?.RequestPause();
                    step = 5;
                    nextAt = EditorApplication.timeSinceStartup + 0.8;
                    break;

                case 5:
                    // Capture 03: Rack Rush Pause panel (compact ~539px + 4 glyphs)
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "03_ingame_pause.png"));
                    step = 6;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 6:
                    // Open Settings inside Pause (QD-19-a: returnToPause stays paused)
                    pausePanel?.OpenSettingsSubpanel();
                    step = 7;
                    nextAt = EditorApplication.timeSinceStartup + 0.8;
                    break;

                case 7:
                    // Capture 04: Paused Settings sub-panel
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "04_pause_settings.png"));
                    step = 8;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 8:
                    // Return to Pause -> Resume -> verify Percent Battle Pause (QD-19-a/b exact repro)
                    pausePanel?.CloseSettingsSubpanel();
                    adapter?.RequestResume();
                    if (driver != null)
                    {
                        driver.QuitToMenu();
                        driver.SelectMode(GameModeKind.PercentBattle);
                        driver.StartInteractiveRun();
                    }
                    step = 9;
                    nextAt = EditorApplication.timeSinceStartup + 1.0;
                    break;

                case 9:
                    adapter?.RequestPause();
                    step = 10;
                    nextAt = EditorApplication.timeSinceStartup + 0.8;
                    break;

                case 10:
                    // Capture 05: Percent Battle Pause panel (for Pillow W x H check vs Web 552x538)
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "05_battle_pause.png"));
                    step = 11;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 11:
                    // Open Difficulty & Venues sharp Web sub-pages for visual audit
                    adapter?.RequestResume();
                    driver?.QuitToMenu();
                    var formal = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
                    formal?.OpenPageForVerify(AiBAFormalMenuController.Page.Difficulty);
                    step = 12;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 12:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "06_difficulty_sharp.png"));
                    var formal2 = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
                    formal2?.OpenPageForVerify(AiBAFormalMenuController.Page.Venues);
                    step = 13;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 13:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "07_venues_sharp.png"));
                    step = 14;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                default:
                    SessionState.SetBool(ActiveKey, false);
                    EditorApplication.update -= Tick;
                    EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                    Debug.Log($"[AiBA][GOLDEN-PATH] Capture complete -> {outDir}");
                    EditorApplication.Exit(0);
                    break;
            }
        }

        private static void TryApplyPortraitGameView()
        {
            try
            {
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                var setCustom = gameViewType.GetMethod("SetCustomResolution", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                setCustom?.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "GoldenPath 720x1280" });
                gameView.Repaint();
            }
            catch { }
        }
    }
}
