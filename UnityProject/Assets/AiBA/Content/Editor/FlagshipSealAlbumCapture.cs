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
    /// Pack B · Flagship seal album: 7-venue 定妆 + formal-path 动态演进对比册.
    /// Production APIs only (star30 + ApplyVenue + Classic StartInteractiveRun + Match cam).
    /// Forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapToProgress / wonder ForceActivate*.
    /// Score-driven wonders (lunar eclipse, flowerCourt high weather) are labeled residual when not formally reachable.
    /// Menu: AiBA/Venues/Run Pack B Flagship Seal Album
    /// Batch: -executeMethod AiBA.Content.Editor.FlagshipSealAlbumCapture.RunSealAlbum
    /// Capture must NOT use -nographics (PIT-07). Do not add -quit (script exits itself).
    /// </summary>
    [InitializeOnLoad]
    public static class FlagshipSealAlbumCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string ActiveKey = "AiBA.PackBSeal.Active";
        private const string VenueIndexKey = "AiBA.PackBSeal.VenueIndex";
        private const string PhaseKey = "AiBA.PackBSeal.Phase";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";
        private const string ReportName = "seal-album-report.txt";
        private const string OutRel = "artifacts/grk-pack-b";

        private static readonly VenueSpec[] Flagships =
        {
            new VenueSpec(VenuePresetKind.Indoor, "indoor", "01", EvolutionKind.None),
            new VenueSpec(VenuePresetKind.Theater90s, "theater90s", "02", EvolutionKind.None),
            new VenueSpec(VenuePresetKind.LunarCrater, "lunarCrater", "03", EvolutionKind.ScoreDrivenResidual),
            new VenueSpec(VenuePresetKind.FlowerCourt, "flowerCourt", "04", EvolutionKind.ScoreDrivenResidual),
            new VenueSpec(VenuePresetKind.WalkingCastle, "walkingCastle", "05", EvolutionKind.AmbientTime),
            new VenueSpec(VenuePresetKind.Rainforest, "rainforest", "06", EvolutionKind.AmbientTime),
            new VenueSpec(VenuePresetKind.ChristmasEve, "christmasEve", "07", EvolutionKind.None),
        };

        private enum EvolutionKind
        {
            None,
            AmbientTime,
            ScoreDrivenResidual
        }

        private static double nextAt;
        private static readonly StringBuilder LiveLog = new StringBuilder();

        private struct VenueSpec
        {
            public readonly VenuePresetKind Kind;
            public readonly string Id;
            public readonly string Ordinal;
            public readonly EvolutionKind Evolution;
            public VenueSpec(VenuePresetKind kind, string id, string ordinal, EvolutionKind evolution)
            {
                Kind = kind;
                Id = id;
                Ordinal = ordinal;
                Evolution = evolution;
            }
        }

        static FlagshipSealAlbumCapture()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        [MenuItem("AiBA/Venues/Run Pack B Flagship Seal Album")]
        public static void RunSealAlbum()
        {
            string outDir = Path.Combine(RepoRoot(), OutRel);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, ReportName),
                "# Pack B flagship seal album — starting\n" +
                $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                $"unity: {Application.unityVersion}\n" +
                $"batchMode={Application.isBatchMode}\n" +
                "path: production driver APIs (ApplyVenue + SelectMode(RackRushClassic) + StartInteractiveRun + Match cam)\n" +
                "forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapToProgress / wonder ForceActivate\n" +
                "experience: 待复核\n\n");

            // Best-effort copy of prior formal stills / web refs for side-by-side notes.
            TryCopyPriorRefs(outDir);

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(VenueIndexKey, 0);
            SessionState.SetInt(PhaseKey, 0);
            LiveLog.Clear();

            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPrefKey, 1);
            PlayerPrefs.Save();

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            TryApplyPortraitGameView();

            var audioHost = new GameObject("PackB_Seal_AudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            if (Application.isBatchMode) AudioListener.pause = true;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[PackB-Seal] Entering Play Mode for flagship seal album");
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            if (Application.isBatchMode) AudioListener.pause = true;
            SessionState.SetInt(PhaseKey, 1);
            nextAt = EditorApplication.timeSinceStartup + 1.6;
            AppendLog("EnteredPlayMode — waiting boot settle");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (nextAt <= 0)
            {
                nextAt = EditorApplication.timeSinceStartup + 0.75;
                return;
            }
            if (EditorApplication.timeSinceStartup < nextAt) return;

            int phase = SessionState.GetInt(PhaseKey, 0);
            int venueIndex = SessionState.GetInt(VenueIndexKey, 0);
            string outDir = Path.Combine(RepoRoot(), OutRel);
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
                        nextAt = EditorApplication.timeSinceStartup + 1.35;
                        break;
                    }

                    case 5:
                    {
                        // 定妆 kickoff frame
                        var specCap = Flagships[venueIndex];
                        rack?.SyncStock();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);

                        string dingFile = $"{specCap.Ordinal}-{specCap.Id}-dingzhuang-formal-runtime.png";
                        string dingPath = Path.Combine(outDir, dingFile);
                        bool ok = CaptureOfficialFrame(dingPath, out string captureMethod);
                        AppendLog($"venue[{venueIndex}] DINGZHUANG {dingFile} ok={ok} method={captureMethod} evidence={(ok ? "FORMAL_RUNTIME_PATH" : "CAPTURE_FAILED")} " +
                                  $"venue={venues.ActiveVenue} fog={RenderSettings.fog} fogStart={RenderSettings.fogStartDistance:F1}");

                        if (specCap.Evolution == EvolutionKind.AmbientTime)
                        {
                            // Warm ambient exclusive FX without score hand-feed, then capture evolution pair.
                            WarmAmbientExclusive(specCap.Kind);
                            SessionState.SetInt(PhaseKey, 6);
                            nextAt = EditorApplication.timeSinceStartup + 2.4;
                        }
                        else
                        {
                            if (specCap.Evolution == EvolutionKind.ScoreDrivenResidual)
                            {
                                AppendLog($"venue[{venueIndex}] EVOLUTION residual: score-driven (lunar eclipse / flowerCourt weather stages) not reached on formal kickoff — no SetShotProgress/ApplyScoreProgression/ForceActivate");
                                File.WriteAllText(
                                    Path.Combine(outDir, $"{specCap.Ordinal}-{specCap.Id}-evolution-RESIDUAL.txt"),
                                    $"RESIDUAL score-driven evolution not formally reachable without hand-feed\nvenue={specCap.Id}\ntime Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n",
                                    new UTF8Encoding(false));
                            }
                            SessionState.SetInt(VenueIndexKey, venueIndex + 1);
                            SessionState.SetInt(PhaseKey, 2);
                            nextAt = EditorApplication.timeSinceStartup + 0.45;
                        }
                        break;
                    }

                    case 6:
                    {
                        var specEvo = Flagships[venueIndex];
                        rack?.SyncStock();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        WarmAmbientExclusive(specEvo.Kind);

                        string evoFile = $"{specEvo.Ordinal}-{specEvo.Id}-evolution-ambient-formal-runtime.png";
                        string evoPath = Path.Combine(outDir, evoFile);
                        bool ok = CaptureOfficialFrame(evoPath, out string captureMethod);
                        AppendLog($"venue[{venueIndex}] EVOLUTION ambient {evoFile} ok={ok} method={captureMethod} evidence={(ok ? "FORMAL_RUNTIME_PATH" : "CAPTURE_FAILED")} " +
                                  $"(time-warmed exclusive FX; NOT score-hand-fed)");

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

        private static void WarmAmbientExclusive(VenuePresetKind kind)
        {
            if (kind == VenuePresetKind.WalkingCastle)
            {
                var fx = UnityEngine.Object.FindFirstObjectByType<WalkingCastleSmokeFlagOverlay>();
                if (fx != null)
                {
                    fx.WarmParticles(3.5f);
                    fx.EditorCapturePump(1f / 30f);
                    AppendLog($"warm castle overlay active={fx.IsActiveForCastle} soot={fx.SootEmitterCount} steam={fx.SteamEmitterCount} flags={fx.FlagRibbonCount}");
                }
                else AppendLog("warm castle overlay MISSING in scene");
            }
            else if (kind == VenuePresetKind.Rainforest)
            {
                var fx = UnityEngine.Object.FindFirstObjectByType<RainforestMossStreamVineOverlay>();
                if (fx != null)
                {
                    fx.WarmParticles(3.5f);
                    fx.EditorCapturePump(1f / 30f);
                    AppendLog($"warm rainforest overlay active={fx.IsActiveForRainforest}");
                }
                else AppendLog("warm rainforest overlay MISSING in scene");
            }
        }

        private static bool CaptureOfficialFrame(string absolutePath, out string method)
        {
            method = "none";
            try
            {
                var cam = Camera.main;
                if (cam == null)
                {
                    AppendLog("FAIL Camera.main missing");
                    return false;
                }

                bool rendered = RenderOfficialCamera(cam, 720, 1280, absolutePath);
                method = rendered ? "Camera.main.Render(MatchRig)" : "render-failed";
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

            int ding = 0, evo = 0, residual = 0;
            var summary = new StringBuilder();
            summary.AppendLine("# Pack B · Flagship seal album report");
            summary.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            summary.AppendLine($"unity: {Application.unityVersion}");
            summary.AppendLine($"batchMode={Application.isBatchMode}");
            summary.AppendLine("experience: 待复核 (do NOT claim 1:1)");
            summary.AppendLine();
            summary.AppendLine("## Path contract");
            summary.AppendLine("- Production APIs only: PlayerRosterSwitcher.SelectPlayer(0)=star30,");
            summary.AppendLine("  VenuePresetManager.ApplyVenue, TrainingGymRackRushDriver.SelectMode(RackRushClassic)+StartInteractiveRun,");
            summary.AppendLine("  TrainingGymCameraRig.SetCameraPreset(Match), BallRackStockVisual.SyncStock.");
            summary.AppendLine("- Ambient evolution warm uses exclusive overlay WarmParticles/EditorCapturePump after formal ApplyVenue (NOT ForceActivate / NOT score hand-feed).");
            summary.AppendLine("- Lunar eclipse / flowerCourt high weather = RESIDUAL without real makes (forbidden SetShotProgress/ApplyScoreProgression/ForceActivate).");
            summary.AppendLine("- NOT a full finger-UI walkthrough.");
            summary.AppendLine();
            summary.AppendLine("## Frames");
            foreach (var spec in Flagships)
            {
                string main = Path.Combine(outDir, $"{spec.Ordinal}-{spec.Id}-dingzhuang-formal-runtime.png");
                bool exists = File.Exists(main) && new FileInfo(main).Length > 128;
                if (exists) ding++;
                summary.AppendLine($"- {(exists ? "OK" : "MISSING")} {Path.GetFileName(main)} evidence={(exists ? "FORMAL_RUNTIME_PATH" : "NONE")}");

                if (spec.Evolution == EvolutionKind.AmbientTime)
                {
                    string evoPath = Path.Combine(outDir, $"{spec.Ordinal}-{spec.Id}-evolution-ambient-formal-runtime.png");
                    bool evoOk = File.Exists(evoPath) && new FileInfo(evoPath).Length > 128;
                    if (evoOk) evo++;
                    summary.AppendLine($"- {(evoOk ? "OK" : "MISSING")} {Path.GetFileName(evoPath)} evidence={(evoOk ? "FORMAL_RUNTIME_PATH" : "NONE")} kind=ambient-time");
                }
                else if (spec.Evolution == EvolutionKind.ScoreDrivenResidual)
                {
                    string res = Path.Combine(outDir, $"{spec.Ordinal}-{spec.Id}-evolution-RESIDUAL.txt");
                    bool has = File.Exists(res);
                    if (has) residual++;
                    summary.AppendLine($"- {(has ? "OK" : "MISSING")} {Path.GetFileName(res)} evidence=RESIDUAL_SCORE_DRIVEN");
                }
            }
            summary.AppendLine();
            summary.AppendLine("## Live log");
            string livePath = Path.Combine(outDir, "seal-album-live.log");
            if (File.Exists(livePath)) summary.Append(File.ReadAllText(livePath));
            else summary.Append(LiveLog);
            summary.AppendLine();

            bool framesOk = ding == Flagships.Length && evo >= 2 && residual >= 2;
            string status = framesOk
                ? $"PASS dingzhuang={ding}/{Flagships.Length} ambientEvo={evo}/2 scoreResidual={residual}/2"
                : $"PARTIAL dingzhuang={ding}/{Flagships.Length} ambientEvo={evo}/2 scoreResidual={residual}/2 okFlag={ok}";
            summary.AppendLine($"## RESULT {status}");
            File.WriteAllText(Path.Combine(outDir, ReportName), summary.ToString(), new UTF8Encoding(false));
            Debug.Log($"[PackB-Seal] {status} → {outDir}");

            if (Application.isBatchMode)
                EditorApplication.Exit(framesOk && ok ? 0 : 1);
            else if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
        }

        private static void TryCopyPriorRefs(string outDir)
        {
            try
            {
                string grk29 = Path.Combine(RepoRoot(), "artifacts/grk-29");
                if (!Directory.Exists(grk29)) return;
                foreach (var spec in Flagships)
                {
                    string src = Path.Combine(grk29, $"{spec.Ordinal}-{spec.Id}-formal-runtime.png");
                    string dst = Path.Combine(outDir, $"ref-grk29-{spec.Ordinal}-{spec.Id}-formal-runtime.png");
                    if (File.Exists(src) && !File.Exists(dst)) File.Copy(src, dst, false);
                    string web = Path.Combine(grk29, $"web-ref-{spec.Id}.png");
                    string webDst = Path.Combine(outDir, $"web-ref-{spec.Id}.png");
                    if (File.Exists(web) && !File.Exists(webDst)) File.Copy(web, webDst, false);
                }
            }
            catch (Exception ex)
            {
                AppendLog("ref copy note: " + ex.Message);
            }
        }

        private static void AppendLog(string line)
        {
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
            LiveLog.AppendLine(stamped);
            Debug.Log("[PackB-Seal] " + line);
            try
            {
                string outDir = Path.Combine(RepoRoot(), OutRel);
                Directory.CreateDirectory(outDir);
                File.AppendAllText(Path.Combine(outDir, "seal-album-live.log"), stamped + "\n");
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
                setCustom?.Invoke(gameView, new object[] { new Vector2(720f, 1280f), "PackB Seal 720x1280" });
                gameView.Repaint();
            }
            catch { }
        }
    }
}
