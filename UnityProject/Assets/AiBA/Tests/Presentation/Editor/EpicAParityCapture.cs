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
    /// Rule #0 Muted Portrait 720x1280 PlayMode Parity Capture for Epic Pack A:
    ///   01_lastshot_lsscorebox.png
    ///   02_share_poster_raw_1080x1920.png & 02_share_poster_modal.png
    ///   03_local_pose_expanded.png
    ///   04_local_pose_strip.png
    /// Outputs to artifacts/epic-a-parity/ for Marvis & user visual verification.
    /// </summary>
    [InitializeOnLoad]
    public static class EpicAParityCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/epic-a-parity";
        private const string ActiveKey = "AiBA.EpicAParityCapture.Active";

        private static int step;
        private static double nextAt;

        static EpicAParityCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt("aiba_boot_shot_seen", 1);
            PlayerPrefs.Save();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();

            var audioHost = new GameObject("EpicACaptureAudioListener");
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
            var hud = UnityEngine.Object.FindFirstObjectByType<TrainingGymHudPlaceholder>();
            var venues = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
            var boot = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var vision = UnityEngine.Object.FindFirstObjectByType<VisionGuideController>();
            if (boot != null && boot.IsRunning) boot.SkipIntro();

            switch (step)
            {
                case 1:
                    // S4-6: Start Last Shot 5v5 with daily lock + .lsScoreBox
                    if (venues != null) venues.ApplyVenue(VenuePresetKind.Theater90s);
                    if (driver != null && hud != null)
                    {
                        driver.SelectMode(GameModeKind.LastShot);
                        var startMethod = typeof(TrainingGymHudPlaceholder).GetMethod("StartSelectedMode", BindingFlags.Instance | BindingFlags.NonPublic);
                        startMethod?.Invoke(hud, null);
                    }
                    step = 2;
                    nextAt = EditorApplication.timeSinceStartup + 1.4;
                    break;

                case 2:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "01_lastshot_lsscorebox.png"));
                    step = 3;
                    nextAt = EditorApplication.timeSinceStartup + 0.8;
                    break;

                case 3:
                    // S9-1: Switch to Rack Rush & show LOCAL POSE expanded floating window
                    if (driver != null)
                    {
                        driver.SelectMode(GameModeKind.RackRushClassic);
                        driver.StartInteractiveRun();
                    }
                    if (vision != null)
                    {
                        vision.Model.ApplySample(new VisionTelemetrySample
                        {
                            state = VisionSessionState.TrackingActive,
                            motionPhase = VisionMotionPhase.Charging,
                            trackingConfidence01 = 0.94f,
                            calibrationProgress01 = 0.94f,
                            timestampSeconds = 1.0
                        });
                        vision.SetHands(new Vector2(0.32f, 0.72f), new Vector2(0.68f, 0.72f));
                        vision.SetCollapsed(false);
                    }
                    step = 4;
                    nextAt = EditorApplication.timeSinceStartup + 1.0;
                    break;

                case 4:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "03_local_pose_expanded.png"));
                    step = 5;
                    nextAt = EditorApplication.timeSinceStartup + 0.7;
                    break;

                case 5:
                    // S9-1 Collapsed vertical POSE strip
                    vision?.SetCollapsed(true);
                    step = 6;
                    nextAt = EditorApplication.timeSinceStartup + 0.8;
                    break;

                case 6:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "04_local_pose_strip.png"));
                    step = 7;
                    nextAt = EditorApplication.timeSinceStartup + 0.6;
                    break;

                case 7:
                    vision?.SetCollapsed(false);
                    vision?.SwitchToTouchFallback();
                    // S8-2: Generate 1080x1920 5-axis radar PNG + show Share Preview Modal in Result state
                    var data = new ShareCardPosterGenerator.ShareCardData
                    {
                        ModeTitle = "投篮机挑战 · RACK RUSH",
                        VenueName = "复古球馆",
                        PlayerName = "TigerBro",
                        Score = 104,
                        Makes = 22,
                        Attempts = 25,
                        BestStreak = 9,
                        RankLetter = "S",
                        RankTitle = "三分雨制造机",
                        FiveAxis01 = new[] { 0.89f, 0.84f, 0.96f, 0.88f, 0.92f }
                    };
                    ShareCardPosterGenerator.ExportPosterPng(data, out Texture2D tex, out string savedPath);
                    if (tex != null)
                    {
                        byte[] rawPng = tex.EncodeToPNG();
                        if (rawPng != null && rawPng.Length > 0)
                            File.WriteAllBytes(Path.Combine(outDir, "02_share_poster_raw_1080x1920.png"), rawPng);
                    }
                    if (driver != null && hud != null)
                    {
                        driver.Advance(35.0);
                        var hudType = typeof(TrainingGymHudPlaceholder);
                        hudType.GetField("sharePosterTex", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(hud, tex);
                        hudType.GetField("sharePosterData", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(hud, data);
                        hudType.GetField("shareSavedPath", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(hud, savedPath);
                        hudType.GetField("sharePreviewOpen", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(hud, true);
                    }
                    step = 8;
                    nextAt = EditorApplication.timeSinceStartup + 0.9;
                    break;

                case 8:
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "02_share_poster_modal.png"));
                    step = 9;
                    nextAt = EditorApplication.timeSinceStartup + 0.6;
                    break;

                case 9:
                    SessionState.SetBool(ActiveKey, false);
                    EditorApplication.update -= Tick;
                    EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                    EditorApplication.ExitPlaymode();
                    EditorApplication.Exit(0);
                    break;
            }
        }

        private static void TryApplyPortraitGameView()
        {
            var gameViewType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null) return;
            var gv = EditorWindow.GetWindow(gameViewType);
            gv?.Focus();
        }
    }
}
