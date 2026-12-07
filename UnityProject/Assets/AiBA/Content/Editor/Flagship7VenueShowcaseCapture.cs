using System;
using System.IO;
using System.Reflection;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-29 · Flagship 7-venue showcase album (720×1280 portrait).
    /// Drives production entry points only: star30 roster + VenuePresetManager.ApplyVenue +
    /// RackRush Classic StartInteractiveRun + TrainingGymCameraRig Match + Game View ScreenCapture.
    /// Forbidden: ForceShow / ApplyScoreProgression / hand-fed wonder states / teleported diagnostic cams labeled as 定妆通过.
    /// Menu: AiBA/Venues/Run GRK-29 Flagship 7 Venue Showcase
    /// Batch: -executeMethod AiBA.Content.Editor.Flagship7VenueShowcaseCapture.RunGrk29
    /// Capture must NOT use -nographics (PIT-07). Mute only in batchmode (PIT-09).
    /// </summary>
    [InitializeOnLoad]
    public static class Flagship7VenueShowcaseCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string ActiveKey = "AiBA.GRK29.Active";
        private const string VenueIndexKey = "AiBA.GRK29.VenueIndex";
        private const string PhaseKey = "AiBA.GRK29.Phase";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";
        private const string ReportName = "showcase-report.txt";

        private static readonly VenueSpec[] Flagships =
        {
            new VenueSpec(VenuePresetKind.Indoor, "indoor", "01"),
            new VenueSpec(VenuePresetKind.Theater90s, "theater90s", "02"),
            new VenueSpec(VenuePresetKind.LunarCrater, "lunarCrater", "03"),
            new VenueSpec(VenuePresetKind.FlowerCourt, "flowerCourt", "04"),
            new VenueSpec(VenuePresetKind.WalkingCastle, "walkingCastle", "05"),
            new VenueSpec(VenuePresetKind.Rainforest, "rainforest", "06"),
            new VenueSpec(VenuePresetKind.ChristmasEve, "christmasEve", "07"),
        };

        private static double nextAt;
        private static readonly StringBuilder LiveLog = new StringBuilder();

        private struct VenueSpec
        {
            public readonly VenuePresetKind Kind;
            public readonly string Id;
            public readonly string Ordinal;
            public VenueSpec(VenuePresetKind kind, string id, string ordinal)
            {
                Kind = kind;
                Id = id;
                Ordinal = ordinal;
            }
        }

        static Flagship7VenueShowcaseCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        [MenuItem("AiBA/Venues/Run GRK-29 Flagship 7 Venue Showcase")]
        public static void RunGrk29()
        {
            string outDir = Path.Combine(RepoRoot(), "artifacts/grk-29");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, ReportName),
                "# GRK-29 flagship 7-venue showcase — starting\n" +
                $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                $"unity: {Application.unityVersion}\n" +
                $"batchMode={Application.isBatchMode}\n" +
                "path: production driver APIs (ApplyVenue + SelectMode(RackRushClassic) + StartInteractiveRun + Match cam + ScreenCapture)\n" +
                "forbidden: ForceShow / ApplyScoreProgression / wonder ForceActivate / teleported diagnostic cam as 定妆\n\n");

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(VenueIndexKey, 0);
            SessionState.SetInt(PhaseKey, 0);
            LiveLog.Clear();

            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPrefKey, 1);
            PlayerPrefs.Save();

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();

            var audioHost = new GameObject("GRK29_AudioListener");
            audioHost.AddComponent<AudioListener>();
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }
            else
            {
                AudioListener.volume = 0f;
            }

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[GRK-29] Entering Play Mode for flagship 7-venue formal-runtime showcase");
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }
            else AudioListener.volume = 0f;

            SessionState.SetInt(PhaseKey, 1);
            nextAt = EditorApplication.timeSinceStartup + 1.6;
            AppendLog("EnteredPlayMode — waiting boot settle");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            // Domain reload clears nextAt; resume after a short settle instead of spinning.
            if (nextAt <= 0)
            {
                nextAt = EditorApplication.timeSinceStartup + 0.75;
                return;
            }
            if (EditorApplication.timeSinceStartup < nextAt) return;

            int phase = SessionState.GetInt(PhaseKey, 0);
            int venueIndex = SessionState.GetInt(VenueIndexKey, 0);
            string outDir = Path.Combine(RepoRoot(), "artifacts/grk-29");
            Directory.CreateDirectory(outDir);

            try
            {
                var boot = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
                if (boot != null && boot.IsRunning) boot.SkipIntro();

                var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                var venues = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
                var roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>();
                var camRig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
                var rack = UnityEngine.Object.FindFirstObjectByType<BallRackStockVisual>();

                if (driver == null || venues == null)
                {
                    AppendLog("FAIL missing TrainingGymRackRushDriver or VenuePresetManager");
                    Finish(false, outDir);
                    return;
                }

                switch (phase)
                {
                    case 1:
                        // Ensure star30 (index 0) before any venue start.
                        if (roster != null && roster.ActiveIndex != 0)
                            roster.SelectPlayer(0);
                        AppendLog($"roster star30 activeIndex={(roster != null ? roster.ActiveIndex.ToString() : "null")} id={(roster != null ? roster.ActivePlayerId : "null")}");
                        SessionState.SetInt(PhaseKey, 2);
                        nextAt = EditorApplication.timeSinceStartup + 0.4;
                        break;

                    case 2:
                        if (venueIndex >= Flagships.Length)
                        {
                            Finish(true, outDir);
                            return;
                        }

                        var spec = Flagships[venueIndex];
                        // Always return to menu so SelectMode is accepted.
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        SessionState.SetInt(PhaseKey, 3);
                        nextAt = EditorApplication.timeSinceStartup + 0.55;
                        AppendLog($"venue[{venueIndex}] {spec.Id} → QuitToMenu");
                        break;

                    case 3:
                    {
                        var specApply = Flagships[venueIndex];
                        venues.ApplyVenue(specApply.Kind);
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        if (roster != null && roster.ActiveIndex != 0) roster.SelectPlayer(0);
                        AppendLog($"venue[{venueIndex}] ApplyVenue({specApply.Kind}) active={venues.ActiveVenue} cam={(camRig != null ? camRig.ActivePresetLabel : "null")}");
                        SessionState.SetInt(PhaseKey, 4);
                        nextAt = EditorApplication.timeSinceStartup + 1.1;
                        break;
                    }

                    case 4:
                    {
                        var specStart = Flagships[venueIndex];
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        driver.SelectMode(GameModeKind.RackRushClassic);
                        driver.StartInteractiveRun();
                        rack?.SyncStock();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        AppendLog($"venue[{venueIndex}] StartInteractiveRun Classic inMenu={driver.IsInMenu} mode={driver.SelectedMode} paused={driver.IsGameplayPaused}");
                        SessionState.SetInt(PhaseKey, 5);
                        // Give Match camera + venue FX one beat to settle; do not ForceShow.
                        nextAt = EditorApplication.timeSinceStartup + 1.35;
                        break;
                    }

                    case 5:
                    {
                        var specCap = Flagships[venueIndex];
                        rack?.SyncStock();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);

                        string fileName = $"{specCap.Ordinal}-{specCap.Id}-formal-runtime.png";
                        string path = Path.Combine(outDir, fileName);
                        bool ok = CaptureOfficialFrame(path, out string captureMethod);
                        string evidence = ok ? "FORMAL_RUNTIME_PATH" : "CAPTURE_FAILED";
                        AppendLog($"venue[{venueIndex}] capture {fileName} ok={ok} method={captureMethod} evidence={evidence} " +
                                  $"venue={venues.ActiveVenue} inMenu={driver.IsInMenu} mode={driver.SelectedMode} " +
                                  $"roster={(roster != null ? roster.ActivePlayerId : "null")} " +
                                  $"rack={(rack != null ? "BallRackStockVisual" : "MISSING")} " +
                                  $"cam={(camRig != null ? camRig.ActivePresetLabel : "null")}");

                        // Advance to next venue.
                        SessionState.SetInt(VenueIndexKey, venueIndex + 1);
                        SessionState.SetInt(PhaseKey, 2);
                        nextAt = EditorApplication.timeSinceStartup + 0.45;
                        break;
                    }

                    default:
                        AppendLog($"unknown phase={phase}");
                        Finish(false, outDir);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppendLog("FAIL exception: " + ex);
                Finish(false, outDir);
            }
        }

        private static bool CaptureOfficialFrame(string absolutePath, out string method)
        {
            method = "none";
            try
            {
                // Batchmode: ScreenCapture often does not land (QD-14 note). Primary album frame =
                // Camera.main under TrainingGymCameraRig Match (official combat cam), NOT a teleported freecam.
                var cam = Camera.main;
                if (cam == null)
                {
                    AppendLog("FAIL Camera.main missing");
                    return false;
                }

                bool rendered = RenderOfficialCamera(cam, 720, 1280, absolutePath);
                method = rendered ? "Camera.main.Render(MatchRig)" : "render-failed";

                // Best-effort Game View dump for GUI / non-batch runs (may no-op in batchmode).
                if (!Application.isBatchMode)
                {
                    string gvPath = absolutePath.Replace(".png", "-gameview.png");
                    ScreenCapture.CaptureScreenshot(gvPath);
                    method = rendered ? "Camera.main.Render(MatchRig)+ScreenCapture.GameView" : method;
                }

                return rendered && File.Exists(absolutePath) && new FileInfo(absolutePath).Length > 128;
            }
            catch (Exception ex)
            {
                AppendLog("capture exception: " + ex.Message);
                method = "exception";
                return false;
            }
        }

        private static bool RenderOfficialCamera(Camera cam, int w, int h, string path)
        {
            // Official Match-rig camera only — do NOT teleport a diagnostic freecam.
            RenderTexture rt = null;
            Texture2D tex = null;
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                return File.Exists(path) && new FileInfo(path).Length > 128;
            }
            catch (Exception ex)
            {
                AppendLog("Camera.main.Render failed: " + ex.Message);
                return false;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (rt != null) rt.Release();
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void Finish(bool ok, string outDir)
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;

            int present = 0;
            var summary = new StringBuilder();
            summary.AppendLine("# GRK-29 flagship 7-venue showcase report");
            summary.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            summary.AppendLine($"unity: {Application.unityVersion}");
            summary.AppendLine($"batchMode={Application.isBatchMode}");
            summary.AppendLine("experience: 待复核 (do NOT claim 1:1)");
            summary.AppendLine();
            summary.AppendLine("## Path contract");
            summary.AppendLine("- Production APIs only: PlayerRosterSwitcher.SelectPlayer(0)=star30,");
            summary.AppendLine("  VenuePresetManager.ApplyVenue, TrainingGymRackRushDriver.SelectMode(RackRushClassic)+StartInteractiveRun,");
            summary.AppendLine("  TrainingGymCameraRig.SetCameraPreset(Match), BallRackStockVisual.SyncStock.");
            summary.AppendLine("- Capture primary = Camera.main.Render under Match rig @720x1280 (NOT teleported diagnostic freecam). ScreenCapture only as GUI best-effort (batchmode often skips it).");
            summary.AppendLine("- NOT a finger-tap UI walkthrough of every menu page; still a live PlayMode Classic rack session per venue.");
            summary.AppendLine("- FORBIDDEN & unused: ForceShow, ApplyScoreProgression, wonder ForceActivate, Editor-only pretty FX.");
            summary.AppendLine();
            summary.AppendLine("## Frames");
            foreach (var spec in Flagships)
            {
                string main = Path.Combine(outDir, $"{spec.Ordinal}-{spec.Id}-formal-runtime.png");
                bool exists = File.Exists(main) && new FileInfo(main).Length > 128;
                if (exists) present++;
                summary.AppendLine($"- {(exists ? "OK" : "MISSING")} {Path.GetFileName(main)} evidence={(exists ? "FORMAL_RUNTIME_PATH" : "NONE")}");
            }
            summary.AppendLine();
            summary.AppendLine("## Live log");
            string livePath = Path.Combine(outDir, "live.log");
            if (File.Exists(livePath)) summary.Append(File.ReadAllText(livePath));
            else summary.Append(LiveLog);
            summary.AppendLine();
            string status = present == Flagships.Length
                ? $"PASS frames={present}/{Flagships.Length}"
                : $"PARTIAL frames={present}/{Flagships.Length}";
            summary.AppendLine($"## RESULT {status} okFlag={ok}");
            File.WriteAllText(Path.Combine(outDir, ReportName), summary.ToString());
            Debug.Log($"[GRK-29] {status} -> {outDir}");

            if (Application.isBatchMode)
                EditorApplication.Exit(present == Flagships.Length && ok ? 0 : 1);
            else if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
        }

        private static void AppendLog(string line)
        {
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
            LiveLog.AppendLine(stamped);
            Debug.Log("[GRK-29] " + line);
            try
            {
                string outDir = Path.Combine(RepoRoot(), "artifacts/grk-29");
                Directory.CreateDirectory(outDir);
                File.AppendAllText(Path.Combine(outDir, "live.log"), stamped + "\n");
            }
            catch { }
        }

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        private static void TryApplyPortraitGameView()
        {
            try
            {
                Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
                if (gameViewType == null) return;
                var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
                var setCustom = gameViewType.GetMethod(
                    "SetCustomResolution",
                    BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                setCustom?.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "GRK-29 720x1280" });
                gameView.Repaint();
            }
            catch
            {
                // Batchmode may lack a Game View window; Camera.main.Render backup still runs.
            }
        }
    }
}
