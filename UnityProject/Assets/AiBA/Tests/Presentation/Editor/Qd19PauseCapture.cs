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
    /// Captures the QD-19 pause panel in percent battle (default), after toggling the
    /// camera and sound quick actions, and in free practice (mode metadata swap).
    /// Portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd19PauseCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd19PauseCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-19";
        private const string ActiveKey = "AiBA.Qd19Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd19Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd19Capture.PrevBootSeen";
        private const string PrevMuteKey = "AiBA.Qd19Capture.PrevMute";
        private const string PortraitIndexKey = "AiBA.Qd19Capture.PortraitIndex";
        private const string PrevSizeIndexKey = "AiBA.Qd19Capture.PrevSizeIndex";
        private const string BootSeenPref = "aiba_boot_shot_seen";
        private const string MutePref = "aiba_ios_audio_muted";

        private static readonly string[] Shots = { "01_pause_battle", "02_pause_toggles", "03_pause_practice" };

        private static double stepAt;
        private static int step;

        static Qd19PauseCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PrevLanguageKey, (int)AiBALocalization.Current);
            SessionState.SetInt(PrevBootSeenKey, PlayerPrefs.GetInt(BootSeenPref, 0));
            SessionState.SetInt(PrevMuteKey, PlayerPrefs.GetInt(MutePref, 0));
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPref, 1);
            PlayerPrefs.SetInt(MutePref, 0);
            PlayerPrefs.Save();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd19CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-19] Run(): entering Play Mode");
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            Screen.SetResolution(720, 1280, false);
            stepAt = EditorApplication.timeSinceStartup + 3.0;
        }

        private static void TryApplyPortraitGameView()
        {
            try
            {
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                var selectedIndex = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                int previous = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                var setCustom = gameViewType.GetMethod("SetCustomResolution", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (setCustom == null) return;
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD19 Portrait 720x1280" });
                gameView.Repaint();
                int custom = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitIndexKey, custom);
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-19] portrait switch failed: " + error.Message);
            }
        }

        private static void RestoreGameView()
        {
            try
            {
                if (SessionState.GetInt(PortraitIndexKey, -1) < 0) return;
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                int previous = SessionState.GetInt(PrevSizeIndexKey, -1);
                if (previous >= 0)
                {
                    var selectedIndex = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    selectedIndex?.SetValue(gameView, previous);
                    gameView.Repaint();
                }
                SessionState.SetInt(PortraitIndexKey, -1);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-19] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-19] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var commands = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>();
            var audio = UnityEngine.Object.FindFirstObjectByType<TrainingGymAudioHaptics>();
            var cameraRig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (driver == null || commands == null) { stepAt = now + 0.5; return; }
                        Directory.CreateDirectory(OutDir);
                        driver.SelectMode(GameModeKind.PercentBattle);
                        driver.StartInteractiveRun();
                        Debug.Log($"[QD-19] battle started mode={driver.SelectedMode} paused={driver.IsGameplayPaused}");
                        break;
                    case 1:
                        if (driver == null || commands == null) { stepAt = now + 0.5; return; }
                        commands.RequestPause();
                        break;
                    case 2:
                        Debug.Log($"[QD-19] pause battle visible paused={driver != null && driver.IsGameplayPaused}");
                        Capture(Shots[0]);
                        break;
                    case 3:
                        audio?.ToggleMute();
                        cameraRig?.SetCameraPreset(GymCameraPreset.BroadcastCorner);
                        break;
                    case 4:
                        Capture(Shots[1]);
                        Debug.Log($"[QD-19] toggled muted={audio != null && audio.IsMuted} cam={cameraRig?.ActivePreset}");
                        break;
                    case 5:
                        commands?.RequestResume();
                        driver?.QuitToMenu();
                        break;
                    case 6:
                        if (driver == null) { stepAt = now + 0.5; return; }
                        if (!driver.IsInMenu) { driver.QuitToMenu(); stepAt = now + 0.5; return; }
                        driver.SelectMode(GameModeKind.FreePractice);
                        driver.StartInteractiveRun();
                        break;
                    case 7:
                        commands?.RequestPause();
                        break;
                    case 8:
                        Capture(Shots[2]);
                        break;
                    case 9:
                    {
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-19] FAIL missing {path}"); }
                        }
                        Debug.Log(all
                            ? "[QD-19] PASS pause panel capture"
                            : "[QD-19] FAIL incomplete capture set");
                        Finish(all);
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-19] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step == 1 ? 0.8
                : step == 2 || step == 3 ? 0.6
                : step == 4 || step == 6 || step == 7 ? 0.8
                : step == 5 ? 0.9
                : step == 8 ? 1.1
                : 0.5;
            stepAt = now + wait;
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-19] queued {name} ({Screen.width}x{Screen.height})");
        }

        private static void Finish(bool pass)
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (SessionState.GetBool(ActiveKey, false))
            {
                AiBALocalization.SetLanguage((AiBALanguage)SessionState.GetInt(PrevLanguageKey, 0));
                PlayerPrefs.SetInt(BootSeenPref, SessionState.GetInt(PrevBootSeenKey, 0));
                PlayerPrefs.SetInt(MutePref, SessionState.GetInt(PrevMuteKey, 0));
                PlayerPrefs.Save();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
