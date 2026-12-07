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
    /// Captures the QD-18 pregame flow: battle difficulty dock with a locked rival, opponent
    /// picker, PERCENT BATTLE matchup card, contest picker with 3 locked rivals and the
    /// "对位介绍" lineup + random draw order. Portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd18PregameCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd18PregameCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-18";
        private const string ActiveKey = "AiBA.Qd18Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd18Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd18Capture.PrevBootSeen";
        private const string HadOppKey = "AiBA.Qd18Capture.HadOpponents";
        private const string PrevOppKey = "AiBA.Qd18Capture.PrevOpponents";
        private const string PortraitIndexKey = "AiBA.Qd18Capture.PortraitIndex";
        private const string PrevSizeIndexKey = "AiBA.Qd18Capture.PrevSizeIndex";
        private const string BootSeenPref = "aiba_boot_shot_seen";

        private static readonly string[] Shots =
        {
            "01_difficulty_battle_dock", "02_picker_battle", "03_battle_intro",
            "04_picker_contest", "05_contest_intro"
        };

        private static double stepAt;
        private static int step;

        static Qd18PregameCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PrevLanguageKey, (int)AiBALocalization.Current);
            SessionState.SetInt(PrevBootSeenKey, PlayerPrefs.GetInt(BootSeenPref, 0));
            SessionState.SetBool(HadOppKey, PlayerPrefs.HasKey(AiBAPregameCardController.PrefKey));
            SessionState.SetString(PrevOppKey, PlayerPrefs.GetString(AiBAPregameCardController.PrefKey, string.Empty));
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.DeleteKey(AiBAPregameCardController.PrefKey);
            PlayerPrefs.Save();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd18CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-18] Run(): entering Play Mode");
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
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD18 Portrait 720x1280" });
                gameView.Repaint();
                int custom = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitIndexKey, custom);
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-18] portrait switch failed: " + error.Message);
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
                Debug.LogWarning("[QD-18] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-18] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var menu = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var pregame = menu != null ? menu.GetComponent<AiBAPregameCardController>() : null;

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (menu == null || driver == null) { stepAt = now + 0.5; return; }
                        if (pregame == null) { stepAt = now + 0.5; return; }
                        driver.SelectMode(GameModeKind.PercentBattle);
                        pregame.OpenPicker(GameModeKind.PercentBattle, menu.ActivePlayerSpec, null);
                        pregame.TogglePick("j23");
                        pregame.ConfirmPicks();
                        menu.OpenDifficulty();
                        Directory.CreateDirectory(OutDir);
                        break;
                    case 1:
                        Capture(Shots[0]);
                        break;
                    case 2:
                        pregame.OpenPicker(GameModeKind.PercentBattle, menu.ActivePlayerSpec, null);
                        break;
                    case 3:
                        Capture(Shots[1]);
                        break;
                    case 4:
                        pregame.ConfirmPicks();
                        pregame.OpenIntro(GameModeKind.PercentBattle, menu.ActivePlayerSpec, null, null);
                        Debug.Log($"[QD-18] battle intro rivals={pregame.Opponents.Count} first={(pregame.Opponents.Count > 0 ? pregame.Opponents[0].Id : "none")}");
                        break;
                    case 5:
                        Capture(Shots[2]);
                        break;
                    case 6:
                        pregame.Close();
                        driver.SelectMode(GameModeKind.ThreePointContest);
                        menu.OpenDifficulty();
                        pregame.OpenPicker(GameModeKind.ThreePointContest, menu.ActivePlayerSpec, null);
                        pregame.TogglePick("k24");
                        pregame.TogglePick("h13");
                        pregame.TogglePick("durant");
                        break;
                    case 7:
                        Capture(Shots[3]);
                        break;
                    case 8:
                        pregame.ConfirmPicks();
                        pregame.OpenIntro(GameModeKind.ThreePointContest, menu.ActivePlayerSpec, null, null);
                        Debug.Log($"[QD-18] contest intro rivals={pregame.Opponents.Count} ids={string.Join(",", System.Linq.Enumerable.Select(pregame.Opponents, o => o.Id))}");
                        break;
                    case 9:
                        Capture(Shots[4]);
                        break;
                    case 10:
                    {
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-18] FAIL missing {path}"); }
                        }
                        var savedBattle = pregame.Saved(GameModeKind.PercentBattle);
                        var savedContest = pregame.Saved(GameModeKind.ThreePointContest);
                        bool prefs = PlayerPrefs.HasKey(AiBAPregameCardController.PrefKey);
                        bool battleOk = savedBattle.Count == 1 && savedBattle[0] == "j23";
                        bool contestOk = savedContest.Count == 3;
                        Debug.Log($"[QD-18] saved battle={string.Join(",", savedBattle)} contest={string.Join(",", savedContest)} prefs={prefs}");
                        Debug.Log(all && prefs && battleOk && contestOk
                            ? "[QD-18] PASS pregame matchup capture"
                            : "[QD-18] FAIL incomplete capture set");
                        Finish(all && prefs && battleOk && contestOk);
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-18] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step == 1 || step == 3 || step == 7 ? 1.0
                : step == 4 || step == 6 || step == 8 ? 0.9
                : step == 5 || step == 9 ? 1.2
                : 0.5;
            stepAt = now + wait;
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-18] queued {name} ({Screen.width}x{Screen.height})");
        }

        private static void Finish(bool pass)
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (SessionState.GetBool(ActiveKey, false))
            {
                AiBALocalization.SetLanguage((AiBALanguage)SessionState.GetInt(PrevLanguageKey, 0));
                PlayerPrefs.SetInt(BootSeenPref, SessionState.GetInt(PrevBootSeenKey, 0));
                if (SessionState.GetBool(HadOppKey, false))
                    PlayerPrefs.SetString(AiBAPregameCardController.PrefKey, SessionState.GetString(PrevOppKey, string.Empty));
                else
                    PlayerPrefs.DeleteKey(AiBAPregameCardController.PrefKey);
                PlayerPrefs.Save();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
