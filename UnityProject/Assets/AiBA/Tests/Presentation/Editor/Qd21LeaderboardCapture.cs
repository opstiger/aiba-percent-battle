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
    /// Captures QD-21: the home leaderboard dock and the full-screen leaderboard page
    /// (全球总榜 / 今日榜, rack rush / speed 100 / percent battle / 3PT contest / last shot)
    /// from the live cover menu. Portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd21LeaderboardCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd21LeaderboardCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-21";
        private const string ActiveKey = "AiBA.Qd21Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd21Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd21Capture.PrevBootSeen";
        private const string PrevMuteKey = "AiBA.Qd21Capture.PrevMute";
        private const string PrevSizeIndexKey = "AiBA.Qd21Capture.PrevSizeIndex";
        private const string PrevSaveExistsKey = "AiBA.Qd21Capture.PrevSaveExists";
        private const string PrevSaveDataKey = "AiBA.Qd21Capture.PrevSaveData";
        private const string BootSeenPref = "aiba_boot_shot_seen";
        private const string MutePref = "aiba_ios_audio_muted";
        private const string SaveFile = "rack-rush-sandbox.json";

        private static readonly string[] Shots =
        {
            "01_home_dock", "02_hub_rackrush", "03_hub_today",
            "04_hub_battle", "05_hub_contest", "06_hub_lastshot"
        };

        private static double stepAt;
        private static int step;

        static Qd21LeaderboardCapture()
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
            SeedSandboxProfile();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd21CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-21] Run(): entering Play Mode");
            EditorApplication.EnterPlaymode();
        }

        private static void SeedSandboxProfile()
        {
            string path = Path.Combine(Application.persistentDataPath, SaveFile);
            bool exists = File.Exists(path);
            SessionState.SetInt(PrevSaveExistsKey, exists ? 1 : 0);
            SessionState.SetString(PrevSaveDataKey, exists ? Convert.ToBase64String(File.ReadAllBytes(path)) : "");
            const string seed =
                "{\"formatVersion\":2,\"installId\":\"qd21-capture\"," +
                "\"profile\":{\"schemaVersion\":2,\"playerId\":\"local-guest\",\"displayName\":\"TigerBro\"," +
                "\"bestRackRushScore\":47,\"totalRuns\":7,\"pendingRetryCount\":0,\"submittedRunIds\":[]}," +
                "\"keys\":[],\"recentRuns\":[],\"pending\":[]}";
            File.WriteAllText(path, seed);
            Debug.Log($"[QD-21] seeded sandbox profile at {path} (prev exists={exists})");
        }

        private static void RestoreSandboxProfile()
        {
            string path = Path.Combine(Application.persistentDataPath, SaveFile);
            bool existed = SessionState.GetInt(PrevSaveExistsKey, 0) == 1;
            string data = SessionState.GetString(PrevSaveDataKey, "");
            try
            {
                if (existed && !string.IsNullOrEmpty(data)) File.WriteAllBytes(path, Convert.FromBase64String(data));
                else if (!existed && File.Exists(path)) File.Delete(path);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-21] sandbox restore failed: " + error.Message);
            }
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
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD21 Portrait 720x1280" });
                gameView.Repaint();
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-21] portrait switch failed: " + error.Message);
            }
        }

        private static void RestoreGameView()
        {
            try
            {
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
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-21] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;
            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-21] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var panel = UnityEngine.Object.FindFirstObjectByType<AiBALeaderboardPanelController>();

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (driver == null || panel == null) { stepAt = now + 0.5; return; }
                        if (!driver.IsInMenu) { stepAt = now + 0.5; return; }
                        Directory.CreateDirectory(OutDir);
                        Debug.Log($"[QD-21] menu ready panel={panel != null} page={driver.SelectedMode}");
                        break;
                    case 1:
                        Capture(Shots[0]);
                        break;
                    case 2:
                        panel.Open("rackrush");
                        Debug.Log($"[QD-21] open rackrush={panel.IsOpen} key={panel.SelectedKey}");
                        break;
                    case 3:
                        Capture(Shots[1]);
                        break;
                    case 4:
                        panel.SetPeriod(true);
                        break;
                    case 5:
                        Capture(Shots[2]);
                        Debug.Log($"[QD-21] today={panel.PeriodToday} key={panel.SelectedKey}");
                        break;
                    case 6:
                        panel.SetPeriod(false);
                        panel.OpenAt(2);
                        break;
                    case 7:
                        Capture(Shots[3]);
                        break;
                    case 8:
                        panel.OpenAt(3);
                        break;
                    case 9:
                        Capture(Shots[4]);
                        break;
                    case 10:
                        panel.OpenAt(4);
                        break;
                    case 11:
                        Capture(Shots[5]);
                        break;
                    case 12:
                    {
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-21] FAIL missing {path}"); }
                        }
                        Debug.Log(all
                            ? "[QD-21] PASS leaderboard dock & hub capture"
                            : "[QD-21] FAIL incomplete capture set");
                        Finish(all);
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-21] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step switch
            {
                1 => 0.9,
                2 => 0.4,
                3 => 0.6,
                4 => 0.4,
                5 => 0.6,
                6 => 0.4,
                7 => 0.6,
                8 => 0.4,
                9 => 0.6,
                10 => 0.4,
                11 => 0.6,
                _ => 0.5
            };
            stepAt = now + wait;
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-21] queued {name} ({Screen.width}x{Screen.height})");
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
                RestoreSandboxProfile();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
