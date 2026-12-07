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
    /// Captures QD-20: menu "i" badges, battle rule card, panoramic rule card, and the
    /// first-run coach marks (hold / sweet zone / percent battle) from live gameplay.
    /// Portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd20ModeInfoCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd20ModeInfoCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-20";
        private const string ActiveKey = "AiBA.Qd20Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd20Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd20Capture.PrevBootSeen";
        private const string PrevMuteKey = "AiBA.Qd20Capture.PrevMute";
        private const string PrevOnboardKey = "AiBA.Qd20Capture.PrevOnboard";
        private const string PortraitIndexKey = "AiBA.Qd20Capture.PortraitIndex";
        private const string PrevSizeIndexKey = "AiBA.Qd20Capture.PrevSizeIndex";
        private const string BootSeenPref = "aiba_boot_shot_seen";
        private const string MutePref = "aiba_ios_audio_muted";
        private const string OnboardPref = "aiba_onboard_v2";

        private static readonly string[] Shots =
        {
            "01_menu_info_badges", "02_info_battle", "03_info_panoramic",
            "04_onboard_hold", "05_onboard_sweet", "06_onboard_battle"
        };

        private static double stepAt;
        private static int step;
        private static int battleWaits;

        static Qd20ModeInfoCapture()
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
            string prevOnboard = PlayerPrefs.GetString(OnboardPref, "");
            SessionState.SetString(PrevOnboardKey, prevOnboard ?? "");
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPref, 1);
            PlayerPrefs.SetInt(MutePref, 0);
            PlayerPrefs.DeleteKey(OnboardPref);
            PlayerPrefs.Save();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd20CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            step = 0;
            battleWaits = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-20] Run(): entering Play Mode");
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
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD20 Portrait 720x1280" });
                gameView.Repaint();
                int custom = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitIndexKey, custom);
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-20] portrait switch failed: " + error.Message);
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
                Debug.LogWarning("[QD-20] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-20] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var commands = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>();
            var modeInfo = UnityEngine.Object.FindFirstObjectByType<AiBAModeInfoAndOnboardUI>();
            var audio = UnityEngine.Object.FindFirstObjectByType<TrainingGymAudioHaptics>();

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (driver == null || commands == null || modeInfo == null) { stepAt = now + 0.5; return; }
                        Directory.CreateDirectory(OutDir);
                        Debug.Log($"[QD-20] menu ready inMenu={driver.IsInMenu} cover video={driver != null}");
                        break;
                    case 1:
                        Capture(Shots[0]);
                        break;
                    case 2:
                        modeInfo?.Open("battle");
                        Debug.Log($"[QD-20] opened battle info open={modeInfo != null && modeInfo.IsOpen}");
                        break;
                    case 3:
                        Capture(Shots[1]);
                        break;
                    case 4:
                        modeInfo?.Open("panoramic");
                        break;
                    case 5:
                        Capture(Shots[2]);
                        break;
                    case 6:
                        modeInfo?.Close();
                        if (driver == null) { stepAt = now + 0.5; return; }
                        driver.SelectMode(GameModeKind.FreePractice);
                        driver.StartInteractiveRun();
                        Debug.Log($"[QD-20] practice started mode={driver.SelectedMode}");
                        break;
                    case 7:
                        Capture(Shots[3]);
                        Debug.Log($"[QD-20] hold bubble shot queued canShoot={driver != null && driver.Session != null && driver.Session.CanShoot}");
                        break;
                    case 8:
                        commands?.RequestBeginCharge();
                        break;
                    case 9:
                        commands?.RequestRelease();
                        break;
                    case 10:
                        Capture(Shots[4]);
                        Debug.Log($"[QD-20] sweet bubble shot queued attempts={driver?.Session.Attempts}");
                        break;
                    case 11:
                        driver?.QuitToMenu();
                        break;
                    case 12:
                        if (driver == null) { stepAt = now + 0.5; return; }
                        if (!driver.IsInMenu) { driver.QuitToMenu(); stepAt = now + 0.5; return; }
                        driver.SelectMode(GameModeKind.PercentBattle);
                        driver.StartInteractiveRun();
                        Debug.Log($"[QD-20] battle started mode={driver.SelectedMode}");
                        break;
                    case 13:
                        if (!TipVisible(modeInfo) && battleWaits++ < 15)
                        {
                            stepAt = now + 0.4;
                            return;
                        }
                        Capture(Shots[5]);
                        Debug.Log($"[QD-20] battle coach mark shot queued state={OnboardDebug(modeInfo)}");
                        break;
                    case 14:
                    {
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-20] FAIL missing {path}"); }
                        }
                        Debug.Log(all
                            ? "[QD-20] PASS mode info & onboarding capture"
                            : "[QD-20] FAIL incomplete capture set");
                        Finish(all);
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-20] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step switch
            {
                1 => 0.8,   // settle menu
                2 => 0.4,
                3 => 0.5,
                4 => 0.4,
                5 => 0.5,
                6 => 0.4,
                7 => 2.4,   // ball feed + hold bubble
                8 => 0.6,   // charge
                9 => 1.8,   // flight + sweet tip delay
                10 => 0.6,
                11 => 1.2,  // back to menu
                12 => 1.0,  // poll for the delayed battle tip
                13 => 0.6,
                _ => 0.5
            };
            stepAt = now + wait;
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static bool TipVisible(AiBAModeInfoAndOnboardUI ui)
        {
            if (ui == null) return false;
            var visible = typeof(AiBAModeInfoAndOnboardUI)
                .GetField("tipVisible", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(ui);
            return visible is bool b && b;
        }

        private static string OnboardDebug(AiBAModeInfoAndOnboardUI ui)
        {
            if (ui == null) return "null";
            try
            {
                var type = typeof(AiBAModeInfoAndOnboardUI);
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                object pending = type.GetField("pendingAt", flags)?.GetValue(ui);
                object visible = type.GetField("tipVisible", flags)?.GetValue(ui);
                object tip = type.GetField("tipText", flags)?.GetValue(ui);
                object seen = type.GetField("seen", flags)?.GetValue(ui);
                object battle = seen?.GetType().GetField("battle")?.GetValue(seen);
                return $"pending={pending} visible={visible} battle={battle} tip={tip}";
            }
            catch (Exception error)
            {
                return "debug failed: " + error.Message;
            }
        }

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-20] queued {name} ({Screen.width}x{Screen.height})");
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
                string prevOnboard = SessionState.GetString(PrevOnboardKey, "");
                if (string.IsNullOrEmpty(prevOnboard)) PlayerPrefs.DeleteKey(OnboardPref);
                else PlayerPrefs.SetString(OnboardPref, prevOnboard);
                PlayerPrefs.Save();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
