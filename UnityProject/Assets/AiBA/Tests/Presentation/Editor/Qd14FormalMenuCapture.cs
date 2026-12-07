using System;
using System.IO;
using System.Reflection;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures the QD-14 formal menu pages (main / difficulty / locker / venues) in Play Mode,
    /// muted, at portrait 720x1280 for the Web side-by-side review.
    /// </summary>
    [InitializeOnLoad]
    public static class Qd14FormalMenuCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-14";
        private const string ActiveSessionKey = "AiBA.Qd14Capture.Active";
        private const string PreviousLanguageKey = "AiBA.Qd14Capture.PrevLanguage";
        private const string PreviousBootSeenKey = "AiBA.Qd14Capture.PrevBootSeen";
        private const string PortraitSizeIndexKey = "AiBA.Qd14Capture.PortraitSizeIndex";
        private const string PreviousSizeIndexKey = "AiBA.Qd14Capture.PrevSizeIndex";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";
        private static readonly string[] Pages = { "01_main_menu", "02_difficulty", "03_player_locker", "04_venue_picker" };

        private static double stepAt;
        private static double lastProgressAt;
        private static int step;
        private static bool introCleared;

        // Domain reload clears static fields, so an in-progress capture re-subscribes from the
        // InitializeOnLoad constructor and keeps going under SessionState.
        static Qd14FormalMenuCapture()
        {
            if (!SessionState.GetBool(ActiveSessionKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveSessionKey, true);
            SessionState.SetInt(PreviousLanguageKey, (int)AiBALocalization.Current);
            SessionState.SetInt(PreviousBootSeenKey, PlayerPrefs.GetInt(BootSeenPrefKey, 0));
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            // Batch PlayMode boots with the scene's Main Camera inactive; give the audio layer a live
            // listener so TrainingGymAudioHaptics.Awake cannot abort the HUD before the menu binds.
            var captureAudioHost = new GameObject("Qd14CaptureAudioListener");
            captureAudioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            introCleared = false;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[QD-14] Run(): entering Play Mode");
            EditorApplication.EnterPlaymode();
        }

        // Screen.SetResolution is ignored in the editor: the Game View size is the real backbuffer.
        private static void TryApplyPortraitGameView()
        {
            try
            {
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                var selectedIndex = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                int previousIndex = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;

                var setCustom = gameViewType.GetMethod("SetCustomResolution", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                if (setCustom == null)
                {
                    Debug.LogWarning("[QD-14] SetCustomResolution unavailable; keeping current Game View size");
                    return;
                }
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD14 Portrait 720x1280" });
                gameView.Repaint();

                int customIndex = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitSizeIndexKey, customIndex);
                SessionState.SetInt(PreviousSizeIndexKey, previousIndex);
                Debug.Log($"[QD-14] Game View -> requested 720x1280 portrait (selected {customIndex}, previous {previousIndex}, screen {Screen.width}x{Screen.height})");
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-14] portrait Game View switch failed, capturing at whatever size is active: " + error.Message);
            }
        }

        private static void RestoreGameView()
        {
            try
            {
                if (SessionState.GetInt(PortraitSizeIndexKey, -1) < 0) return;
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                int previousIndex = SessionState.GetInt(PreviousSizeIndexKey, -1);
                if (previousIndex >= 0)
                {
                    var selectedIndex = gameViewType.GetProperty("selectedSizeIndex", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    selectedIndex?.SetValue(gameView, previousIndex);
                    gameView.Repaint();
                }
                SessionState.SetInt(PortraitSizeIndexKey, -1);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-14] Game View restore failed: " + error.Message);
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            Debug.Log($"[QD-14] playModeStateChanged: {state}");
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            Screen.SetResolution(720, 1280, false);
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            lastProgressAt = EditorApplication.timeSinceStartup;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (stepAt <= 0) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - lastProgressAt > 60.0)
            {
                Debug.LogError("[QD-14] watchdog timeout — Play Mode stopped progressing");
                Finish(false);
                return;
            }

            var menu = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
            // BootShotIntroController early-returns TrainingGymHudPlaceholder.OnGUI while it runs,
            // which would hide every menu page; dismiss it before the first capture.
            if (!introCleared)
            {
                var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
                if (intro != null && intro.IsRunning)
                {
                    intro.SkipIntro();
                    Debug.Log("[QD-14] skipped boot intro");
                }
                introCleared = true;
                Debug.Log($"[QD-14] play-mode screen {Screen.width}x{Screen.height}");
                lastProgressAt = now;
                stepAt = now + 1.2;
                return;
            }
            if (step > 0 && step <= Pages.Length)
            {
                string previous = PagePath(Pages[step - 1]);
                Debug.Log(File.Exists(previous) && new FileInfo(previous).Length > 2048
                    ? $"[QD-14] CAPTURED {Pages[step - 1]} ({Screen.width}x{Screen.height})"
                    : $"[QD-14] MISSING {previous}");
            }

            if (step < Pages.Length)
            {
                if (menu == null)
                {
                    Debug.LogError("[QD-14] AiBAFormalMenuController not found");
                    Finish(false);
                    return;
                }
                switch (step)
                {
                    case 0: menu.OpenMain(); break;
                    case 1: menu.OpenDifficulty(); break;
                    case 2: menu.OpenLocker(); break;
                    case 3: menu.OpenVenues(); break;
                }
                Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder)));
                string path = PagePath(Pages[step]);
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log($"[QD-14] queued {Pages[step]} -> {path}");
            }
            else
            {
                bool all = true;
                foreach (string page in Pages)
                {
                    string path = PagePath(page);
                    if (!File.Exists(path) || new FileInfo(path).Length <= 2048)
                    {
                        all = false;
                        Debug.LogError($"[QD-14] FAIL missing {path}");
                    }
                }
                Debug.Log(all ? "[QD-14] PASS all four pages captured" : "[QD-14] FAIL incomplete capture set");
                Finish(all);
                return;
            }

            step++;
            lastProgressAt = now;
            stepAt = now + 1.4;
        }

        private static string PagePath(string page) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder, page + ".png"));

        private static void Finish(bool pass)
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (SessionState.GetBool(ActiveSessionKey, false))
                AiBALocalization.SetLanguage((AiBALanguage)SessionState.GetInt(PreviousLanguageKey, 0));
            // SkipIntro persists "seen" and forces the flagship venue; both are restored here.
            PlayerPrefs.SetInt(BootSeenPrefKey, SessionState.GetInt(PreviousBootSeenKey, 0));
            PlayerPrefs.Save();
            RestoreGameView();
            SessionState.SetBool(ActiveSessionKey, false);
            stepAt = 0;
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
