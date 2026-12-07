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
    /// Captures the QD-16 gear lab: difficulty dock, gear page, and the worn five-slot loadout
    /// (shoes-blaze / sleeve-ice / knee-hex-black / comp-hex-black / band-gold) on jean in live
    /// Classic Rack Rush, portrait 720x1280, muted.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd16GearCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd16GearCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutputFolder = "../../artifacts/qd-16";
        private const string ActiveKey = "AiBA.Qd16Capture.Active";
        private const string PrevLanguageKey = "AiBA.Qd16Capture.PrevLanguage";
        private const string PrevBootSeenKey = "AiBA.Qd16Capture.PrevBootSeen";
        private const string PrevGearKey = "AiBA.Qd16Capture.PrevGear";
        private const string HadGearKey = "AiBA.Qd16Capture.HadGear";
        private const string PortraitIndexKey = "AiBA.Qd16Capture.PortraitIndex";
        private const string PrevSizeIndexKey = "AiBA.Qd16Capture.PrevSizeIndex";
        private const string BootSeenPref = "aiba_boot_shot_seen";

        private static readonly (string slot, string id)[] Loadout =
        {
            ("Shoes", "shoes-blaze"),
            ("Sleeve", "sleeve-ice"),
            ("Knee", "knee-hex-black"),
            ("Compression", "comp-hex-black"),
            ("Band", "band-gold")
        };

        private static readonly string[] Shots =
        {
            "01_difficulty_gear_dock", "02_gear_lab", "03_worn_front", "04_worn_side",
            "05_worn_torso_closeup", "06_worn_feet_closeup", "07_worn_head_closeup"
        };

        private static double stepAt;
        private static int step;

        static Qd16GearCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PrevLanguageKey, (int)AiBALocalization.Current);
            SessionState.SetInt(PrevBootSeenKey, PlayerPrefs.GetInt(BootSeenPref, 0));
            SessionState.SetBool(HadGearKey, PlayerPrefs.HasKey(AiBAGearEquipController.PrefKey));
            SessionState.SetString(PrevGearKey, PlayerPrefs.GetString(AiBAGearEquipController.PrefKey, string.Empty));
            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();
            var audioHost = new GameObject("Qd16CaptureAudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;

            step = 0;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            stepAt = EditorApplication.timeSinceStartup + 3.0;
            Debug.Log("[QD-16] Run(): entering Play Mode");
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
                setCustom.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "QD16 Portrait 720x1280" });
                gameView.Repaint();
                int custom = selectedIndex != null ? (int)selectedIndex.GetValue(gameView) : -1;
                SessionState.SetInt(PortraitIndexKey, custom);
                SessionState.SetInt(PrevSizeIndexKey, previous);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[QD-16] portrait switch failed: " + error.Message);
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
                Debug.LogWarning("[QD-16] Game View restore failed: " + error.Message);
            }
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < stepAt) return;

            if (now - stepAt > 60.0 && step > 0)
            {
                Debug.LogError($"[QD-16] watchdog timeout at step {step}");
                Finish(false);
                return;
            }

            var menu = UnityEngine.Object.FindFirstObjectByType<AiBAFormalMenuController>();
            var gear = UnityEngine.Object.FindFirstObjectByType<AiBAGearEquipController>();
            var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            var roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>();

            try
            {
                switch (step)
                {
                    case 0:
                        if (intro != null && intro.IsRunning) intro.SkipIntro();
                        if (menu == null || gear == null) { stepAt = now + 0.5; return; }
                        foreach (var entry in Loadout)
                            gear.Equip((GearSlot)Enum.Parse(typeof(GearSlot), entry.slot), entry.id);
                        gear.SetActiveSlot(GearSlot.Shoes);
                        menu.OpenDifficulty();
                        Directory.CreateDirectory(OutDir);
                        Capture(Shots[0]);
                        break;
                    case 1:
                        menu.OpenGear();
                        Capture(Shots[1]);
                        break;
                    case 2:
                        roster?.SelectPlayer(2);
                        driver?.StartInteractiveRun();
                        var hud = UnityEngine.Object.FindFirstObjectByType<TrainingGymHudPlaceholder>();
                        if (hud != null) hud.enabled = false;
                        Debug.Log($"[QD-16] run started, hud hidden={hud != null}, player={(roster != null ? roster.ActivePlayerId : "?")}");
                        break;
                    case 3:
                    {
                        rig?.SetCameraPreset(GymCameraPreset.Front);
                        var spawned = GameObject.Find("ActiveShooter_" + (roster != null ? roster.ActivePlayerId : "jean"));
                        var m = gear != null ? gear.Mods() : GearModifiers.Neutral;
                        Debug.Log($"[QD-16] shooter={(spawned != null ? spawned.name : "missing")} visuals={(gear != null ? gear.WornVisualCount : -1)} " +
                            $"mods speed={m.Speed:F2} aim={m.Aim:F2} clutch={m.Clutch:F2} activeSlot={(gear != null ? gear.ActiveSlot.ToString() : "?")}");
                        break;
                    }
                    case 4:
                        rig?.SetCameraPreset(GymCameraPreset.Front);
                        Capture(Shots[2]);
                        break;
                    case 5:
                        rig?.SetCameraPreset(GymCameraPreset.SideClear);
                        break;
                    case 6:
                        rig?.SetCameraPreset(GymCameraPreset.SideClear);
                        Capture(Shots[3]);
                        break;
                    case 7:
                        FrameCloseup(1.15f, 1.7f);
                        break;
                    case 8:
                        Capture(Shots[4]);
                        break;
                    case 9:
                        FrameCloseup(0.28f, 1.15f);
                        break;
                    case 10:
                        Capture(Shots[5]);
                        break;
                    case 11:
                        FrameCloseup(1.62f, 0.95f);
                        break;
                    case 12:
                        Capture(Shots[6]);
                        break;
                    case 13:
                        bool all = true;
                        foreach (var name in Shots)
                        {
                            string path = Path.Combine(OutDir, name + ".png");
                            bool ok = File.Exists(path) && new FileInfo(path).Length > 4096;
                            if (!ok) { all = false; Debug.LogError($"[QD-16] FAIL missing {path}"); }
                        }
                        Debug.Log(all ? "[QD-16] PASS gear lab + worn five-slot capture" : "[QD-16] FAIL incomplete capture set");
                        Finish(all);
                        return;
                }
            }
            catch (Exception error)
            {
                Debug.LogError("[QD-16] " + error);
                Finish(false);
                return;
            }

            step++;
            double wait = step == 2 ? 0.6
                : step == 3 ? 2.0
                : step == 4 || step == 6 || step == 8 || step == 10 || step == 12 ? 1.2
                : step == 7 || step == 9 || step == 11 ? 0.5
                : 0.5;
            stepAt = now + wait;
        }

        private static void FrameCloseup(float targetHeight, float distance)
        {
            var roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>();
            var shooter = GameObject.Find("ActiveShooter_" + (roster != null ? roster.ActivePlayerId : "jean"));
            var cam = Camera.main;
            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            if (shooter == null || cam == null) return;
            rig?.SetCameraPreset(GymCameraPreset.Front);
            if (rig != null) rig.enabled = false;
            var center = shooter.transform.position + Vector3.up * 1.15f;
            var dir = cam.transform.position - center;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = -shooter.transform.forward;
            dir.Normalize();
            var target = shooter.transform.position + Vector3.up * targetHeight;
            cam.transform.position = target + dir * distance + Vector3.up * 0.05f;
            cam.transform.LookAt(target);
        }

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, OutputFolder));

        private static void Capture(string name)
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[QD-16] queued {name} ({Screen.width}x{Screen.height})");
        }

        private static void Finish(bool pass)
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (SessionState.GetBool(ActiveKey, false))
            {
                AiBALocalization.SetLanguage((AiBALanguage)SessionState.GetInt(PrevLanguageKey, 0));
                PlayerPrefs.SetInt(BootSeenPref, SessionState.GetInt(PrevBootSeenKey, 0));
                if (SessionState.GetBool(HadGearKey, false))
                    PlayerPrefs.SetString(AiBAGearEquipController.PrefKey, SessionState.GetString(PrevGearKey, string.Empty));
                else
                    PlayerPrefs.DeleteKey(AiBAGearEquipController.PrefKey);
                PlayerPrefs.Save();
            }
            RestoreGameView();
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
