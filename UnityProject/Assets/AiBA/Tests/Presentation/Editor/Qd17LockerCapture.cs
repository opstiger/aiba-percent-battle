using System;
using System.IO;
using System.Reflection;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures the QD-17 locker workshop: custom-player entry dock, live 3D turntable from
    /// front/side/back, a full re-dress variant (celtic/dark/hoodie/mask/afro/gold/vice shoes)
    /// and the reset state, portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd17LockerCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd17LockerCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-17";
        private const string ActiveKey = "AiBA.Qd17Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd17Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd17Capture.PrevBootSeen";
        private const string HadCustomKey = "AiBA.Qd17Capture.HadCustom";
        private const string PrevCustomKey = "AiBA.Qd17Capture.PrevCustom";
        private const string HadActiveKey = "AiBA.Qd17Capture.HadActive";
        private const string PrevActiveKey = "AiBA.Qd17Capture.PrevActive";
        private const string PortraitIndexKey = "AiBA.Qd17Capture.PortraitIndex";
        private const string PrevSizeIndexKey = "AiBA.Qd17Capture.PrevSizeIndex";
        private const string BootSeenPref = "aiba_boot_shot_seen";

        private static readonly string[] Shots =
        {
            "01_locker_custom_dock", "02_workshop_front", "03_workshop_side", "04_workshop_back",
            "05_workshop_variant", "06_workshop_reset"
        };

        private static double stepAt;
        private static int step;

        static Qd17LockerCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PrevLanguageKey, (int)AiBALocalization.Current);
            SessionState.SetInt(PrevBootSeenKey, PlayerPrefs.GetInt(BootSeenPref, 0));
            SessionState.SetBool(HadCustomKey, PlayerPrefs.HasKey(AiBALocker3DPreviewRig.PrefKey));
            SessionState.SetString(PrevCustomKey, PlayerPrefs.GetString(AiBALocker3DPreviewRig.PrefKey, string.Empty));
            SessionState.SetBool(HadActiveKey, PlayerPrefs.HasKey(AiBALocker3DPreviewRig.ActivePrefKey));
            SessionState.SetInt(PrevActiveKey, PlayerPrefs.GetInt(AiBALocker3DPreviewRig.ActivePrefKey, 0));
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd17CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-17] Run(): entering Play Mode");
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
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD17 Portrait 720x1280" });
                gameView.Repaint();
                int custom = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitIndexKey, custom);
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-17] portrait switch failed: " + error.Message);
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
                Debug.LogWarning("[QD-17] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-17] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var menu = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var rig = UnityEngine.Object.FindFirstObjectByType<AiBALocker3DPreviewRig>();

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (menu == null) { stepAt = now + 0.5; return; }
                        menu.OpenLocker();
                        Directory.CreateDirectory(OutDir);
                        Capture(Shots[0]);
                        break;
                    case 1:
                        menu.OpenCustom();
                        break;
                    case 2:
                        if (rig == null) { stepAt = now + 0.5; return; }
                        rig.SetView(0f, 0f);
                        Debug.Log($"[QD-17] rig ready state=\"{JsonUtility.ToJson(rig.State)}\" rating={rig.Rating} tex={(rig.PreviewTexture != null ? rig.PreviewTexture.width + "x" + rig.PreviewTexture.height : "none")}");
                        Capture(Shots[1]);
                        break;
                    case 3:
                        rig?.SetView(90f, 0f);
                        break;
                    case 4:
                        Capture(Shots[2]);
                        break;
                    case 5:
                        rig?.SetView(180f, 0f);
                        break;
                    case 6:
                        Capture(Shots[3]);
                        break;
                    case 7:
                        if (rig != null)
                        {
                            rig.Pick("jersey", "celtic");
                            rig.Pick("skin", "dark");
                            rig.Pick("top", "hoodie");
                            rig.Pick("head", "mask");
                            rig.Pick("hair", "afro");
                            rig.Pick("hairColor", "gold");
                            rig.PickShoe(5);
                            rig.SetNumber("23");
                            rig.SetView(35f, 4f);
                        }
                        break;
                    case 8:
                        Capture(Shots[4]);
                        if (rig != null)
                            Debug.Log($"[QD-17] variant state=\"{JsonUtility.ToJson(rig.State)}\" rating={rig.Rating} profile speed={rig.ShotProfile.Speed:F2} window={rig.ShotProfile.Window:F2} arc={rig.ShotProfile.Arc:F2}");
                        break;
                    case 9:
                        rig?.ResetAll();
                        rig?.SetView(0f, 0f);
                        break;
                    case 10:
                        Capture(Shots[5]);
                        break;
                    case 11:
                    {
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-17] FAIL missing {path}"); }
                        }
                        bool persisted = PlayerPrefs.HasKey(AiBALocker3DPreviewRig.PrefKey);
                        Debug.Log(persisted ? "[QD-17] prefs persisted under " + AiBALocker3DPreviewRig.PrefKey : "[QD-17] FAIL prefs missing");
                        Debug.Log(all && persisted ? "[QD-17] PASS locker workshop turntable capture" : "[QD-17] FAIL incomplete capture set");
                        Finish(all && persisted);
                        return;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-17] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step == 2 ? 1.2
                : step == 3 || step == 5 || step == 7 ? 0.5
                : step == 4 || step == 6 || step == 8 || step == 10 ? 1.0
                : 0.6;
            stepAt = now + wait;
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-17] queued {name} ({Screen.width}x{Screen.height})");
        }

        private static void Finish(bool pass)
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (SessionState.GetBool(ActiveKey, false))
            {
                AiBALocalization.SetLanguage((AiBALanguage)SessionState.GetInt(PrevLanguageKey, 0));
                PlayerPrefs.SetInt(BootSeenPref, SessionState.GetInt(PrevBootSeenKey, 0));
                if (SessionState.GetBool(HadCustomKey, false))
                    PlayerPrefs.SetString(AiBALocker3DPreviewRig.PrefKey, SessionState.GetString(PrevCustomKey, string.Empty));
                else
                    PlayerPrefs.DeleteKey(AiBALocker3DPreviewRig.PrefKey);
                if (SessionState.GetBool(HadActiveKey, false))
                    PlayerPrefs.SetInt(AiBALocker3DPreviewRig.ActivePrefKey, SessionState.GetInt(PrevActiveKey, 0));
                else
                    PlayerPrefs.DeleteKey(AiBALocker3DPreviewRig.ActivePrefKey);
                PlayerPrefs.Save();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
