// MARVIS-10 evidence probe: drives one round per venue through the shipped live flow
// (menu -> start -> shot -> pause/resume -> retry -> run end -> replay availability)
// using the same entry points the HUD buttons call. Editor-only, evidence only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    public static class Marvis10VenueFlowProbe
    {
        private const string LogTag = "[marvis10]";
        private const string ArmedKey = "Marvis10VenueFlowProbe.Armed";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string DoneFileName = "flow_done.json";
        private const int ShortSide = 720;

        private static readonly VenuePresetKind[] Venues =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.Rainforest,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.ChristmasEve
        };

        private static readonly string[] Keys =
        {
            "indoor", "theater90s", "flowerCourt", "rainforest", "walkingCastle", "christmasEve"
        };

        [Serializable]
        private class StepRecord
        {
            public string step;
            public string reached = "unknown";
            public string detail = string.Empty;
            public string image = string.Empty;
        }

        [Serializable]
        private class VenueRecord
        {
            public string venueKey;
            public string venueLabel = string.Empty;
            public int venueIndexInMenu;
            public string requestedKind = string.Empty;
            public string activeKindAfterSwitch = string.Empty;
            public long runIdAtStart;
            public long runIdAfterRetry;
            public int attempts;
            public int makes;
            public int scoreAtResult;
            public int ticksBeforePause = -1;
            public int ticksAfterPauseAdvance = -1;
            public int replayBufferedFrames;
            public bool replayActionVisible;
            public bool replayCameraPipAvailable;
            public string replayActionLabel = string.Empty;
            public string replayAvailabilityNote = string.Empty;
            public string replayExportStatus = string.Empty;
            public int replayExportedFrames;
            public string replayVideo = string.Empty;
            public List<StepRecord> steps = new List<StepRecord>();
        }

        [Serializable]
        private class ProbeReport
        {
            public string unityVersion = string.Empty;
            public string platform = string.Empty;
            public bool isEditor;
            public string scenePath = string.Empty;
            public string screen = string.Empty;
            public string branchNote = string.Empty;
            public string startedAt = string.Empty;
            public string finishedAt = string.Empty;
            public string note = string.Empty;
            public bool aborted;
            public string abortReason = string.Empty;
            public List<VenueRecord> venues = new List<VenueRecord>();
        }

        private static ProbeReport report;
        private static string outputDir;
        private static double deadline;
        private static bool finished;
        private static bool pendingEnter = true;
        private static int settleFrames;

        private static TrainingGymRackRushDriver driver;
        private static VenuePresetManager venueManager;
        private static RackRushCommandAdapter commands;
        private static TrainingGymLiveReplayBridge replay;
        private static Camera targetCamera;

        private static int venueIndex;
        private static int stage;
        private static int gate;
        private static int waitFrames;
        private static VenueRecord current;
        private static CaptureSink sink;

        static Marvis10VenueFlowProbe()
        {
            if (SessionState.GetBool(ArmedKey, false)) Arm();
        }

        public static void Run()
        {
            outputDir = GetOutputDir();
            Directory.CreateDirectory(outputDir);

            report = new ProbeReport
            {
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                isEditor = Application.isEditor,
                scenePath = ScenePath,
                startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                note = "Unity 渲染通过 Camera.Render + RenderTexture 输出，IMGUI 菜单/HUD 不进入截图；菜单步骤以状态字段记录。"
            };

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.Log($"{LogTag} scene-open-failed {ScenePath}");
                WriteDone(false, "scene-open-failed");
                EditorApplication.Exit(2);
                return;
            }

            var drivers = UnityEngine.Object.FindObjectsByType<TrainingGymRackRushDriver>(FindObjectsSortMode.None);
            if (drivers.Length != 1)
            {
                Debug.Log($"{LogTag} driver-count={drivers.Length} expected=1");
                WriteDone(false, $"driver-count={drivers.Length}");
                EditorApplication.Exit(3);
                return;
            }

            Debug.Log($"{LogTag} start unity={Application.unityVersion} platform={Application.platform} batch={Application.isBatchMode} out={outputDir}");
            SessionState.SetBool(ArmedKey, true);
            Arm();
        }

        private static void Arm()
        {
            finished = false;
            pendingEnter = true;
            settleFrames = 0;
            venueIndex = 0;
            stage = 0;
            gate = 0;
            waitFrames = 0;
            current = null;
            driver = null;
            venueManager = null;
            commands = null;
            replay = null;
            targetCamera = null;
            deadline = EditorApplication.timeSinceStartup + TimeoutSeconds();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static double TimeoutSeconds()
        {
            var raw = Environment.GetEnvironmentVariable("MARVIS10_TIMEOUT");
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 30 ? value : 900;
        }

        private static string GetOutputDir()
        {
            var raw = Environment.GetEnvironmentVariable("MARVIS10_OUT");
            if (!string.IsNullOrEmpty(raw)) return raw;
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/marvis/MARVIS-10"));
        }

        private static void Tick()
        {
            if (finished) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                {
                    Abort("probe-timeout");
                    return;
                }

                if (pendingEnter)
                {
                    if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    {
                        settleFrames = 0;
                        return;
                    }

                    if (++settleFrames < 20) return;
                    pendingEnter = false;
                    Debug.Log($"{LogTag} entering play mode after settle frames={settleFrames}");
                    EditorApplication.EnterPlaymode();
                    return;
                }

                if (!EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying)
                    return;

                if (!CacheReferences()) return;

                if (gate > 0) { gate--; return; }
                if (waitFrames > 0 && --waitFrames > 0) return;

                Step();
            }
            catch (Exception error)
            {
                Debug.Log($"{LogTag} exception {error}");
                Abort("exception: " + error.GetType().Name + " " + error.Message);
            }
        }

        private static bool CacheReferences()
        {
            if (driver == null) driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>(FindObjectsInactive.Include);
            if (driver == null) return false;
            if (venueManager == null) venueManager = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>(FindObjectsInactive.Include);
            if (commands == null) commands = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>(FindObjectsInactive.Include);
            if (replay == null) replay = UnityEngine.Object.FindFirstObjectByType<TrainingGymLiveReplayBridge>(FindObjectsInactive.Include);
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return false;

            if (sink == null)
            {
                sink = new CaptureSink(Path.Combine(outputDir, "replay-frames"));
                TrainingGymLiveReplayBridge.RegisterExportSink(() => sink);
                AudioListener.volume = 0f;
                report.screen = $"{Screen.width}x{Screen.height}";
                report.branchNote = Screen.height > Screen.width ? "portrait viewport" : "landscape viewport (editor game view)";
                Debug.Log($"{LogTag} refs driver=ok venues={(venueManager != null)} commands={(commands != null)} replay={(replay != null)} screen={report.screen}");
            }

            return replay != null && commands != null && venueManager != null;
        }

        private static void Step()
        {
            switch (stage)
            {
                case 0: // enter menu
                    if (!driver.IsInMenu) driver.QuitToMenu();
                    gate = 3;
                    stage = 1;
                    break;

                case 1: // switch venue through the shipped menu picker path
                    current = new VenueRecord
                    {
                        venueKey = Keys[venueIndex],
                        requestedKind = Venues[venueIndex].ToString()
                    };
                    venueManager.ApplyVenue(Venues[venueIndex]);
                    current.activeKindAfterSwitch = venueManager.ActiveVenue.ToString();
                    current.venueIndexInMenu = (int)venueManager.ActiveVenue + 1;
                    current.venueLabel = venueManager.ActiveVenueLabel;
                    gate = 8;
                    stage = 2;
                    break;

                case 2:
                    AddStep("换场(菜单选场)", venueManager.ActiveVenue == Venues[venueIndex],
                        $"requested={current.requestedKind} active={current.activeKindAfterSwitch} label={current.venueLabel} index={(current.venueIndexInMenu)}/15",
                        Capture($"01_menu_{current.venueKey}"));
                    driver.SelectMode(GameModeKind.RackRushClassic);
                    driver.StartInteractiveRun();
                    gate = 3;
                    stage = 3;
                    break;

                case 3:
                    driver.Advance(0.25);
                    current.runIdAtStart = Session().Current.runId;
                    AddStep("开局", !driver.IsInMenu && !driver.IsResultVisible && driver.Session.AcceptsInput,
                        $"isInMenu={driver.IsInMenu} isResult={driver.IsResultVisible} runId={current.runIdAtStart} remainingTicks={Session().Current.remainingTicks}",
                        Capture($"02_started_{current.venueKey}"));
                    commands.RequestBeginCharge();
                    gate = 2;
                    stage = 4;
                    break;

                case 4:
                    driver.Advance(0.5);
                    AddStep("出手-蓄力", commands.IsHoldingCharge || Session().Current.phase == RackRushPhase.Charging,
                        $"isHoldingCharge={commands.IsHoldingCharge} phase={Session().Current.phase}",
                        Capture($"03_charge_{current.venueKey}"));
                    commands.RequestRelease();
                    gate = 2;
                    stage = 5;
                    break;

                case 5:
                    driver.Advance(0.12);
                    AddStep("出手-飞行", Session().BallInFlight || Session().Current.phase != RackRushPhase.Ready,
                        $"ballInFlight={Session().BallInFlight} phase={Session().Current.phase}",
                        Capture($"04_flight_{current.venueKey}"));
                    driver.Advance(4.0);
                    gate = 2;
                    stage = 6;
                    break;

                case 6:
                    current.attempts = Session().Attempts;
                    current.makes = Session().Makes;
                    AddStep("出手-结果", current.attempts >= 1,
                        $"attempts={current.attempts} makes={current.makes} score={Session().Current.totalScore} phase={Session().Current.phase}",
                        Capture($"05_shot_resolved_{current.venueKey}"));
                    commands.RequestPause();
                    gate = 2;
                    stage = 7;
                    break;

                case 7:
                    current.ticksBeforePause = Session().Current.remainingTicks;
                    driver.Advance(1.5);
                    current.ticksAfterPauseAdvance = Session().Current.remainingTicks;
                    AddStep("暂停", driver.IsGameplayPaused && current.ticksBeforePause == current.ticksAfterPauseAdvance,
                        $"isGameplayPaused={driver.IsGameplayPaused} ticksBefore={current.ticksBeforePause} ticksAfterAdvance1.5s={current.ticksAfterPauseAdvance}",
                        Capture($"06_paused_{current.venueKey}"));
                    commands.RequestResume();
                    gate = 2;
                    stage = 8;
                    break;

                case 8:
                    driver.Advance(0.5);
                    AddStep("暂停-恢复", !driver.IsGameplayPaused && Session().Current.remainingTicks < current.ticksAfterPauseAdvance,
                        $"isGameplayPaused={driver.IsGameplayPaused} remainingTicks={Session().Current.remainingTicks}",
                        Capture($"07_resumed_{current.venueKey}"));
                    driver.RetryInteractiveRun();
                    gate = 3;
                    stage = 9;
                    break;

                case 9:
                    driver.Advance(0.25);
                    current.runIdAfterRetry = Session().Current.runId;
                    AddStep("重开", !driver.IsInMenu && current.runIdAfterRetry > current.runIdAtStart && Session().Current.totalScore == 0,
                        $"runIdBefore={current.runIdAtStart} runIdAfter={current.runIdAfterRetry} score={Session().Current.totalScore} remainingTicks={Session().Current.remainingTicks}",
                        Capture($"08_restarted_{current.venueKey}"));
                    commands.RequestBeginCharge();
                    gate = 2;
                    stage = 10;
                    break;

                case 10:
                    driver.Advance(0.5);
                    commands.RequestRelease();
                    gate = 2;
                    stage = 11;
                    break;

                case 11:
                    driver.Advance(4.0);
                    gate = 2;
                    stage = 12;
                    break;

                case 12:
                    driver.Advance(90.0);
                    gate = 3;
                    stage = 13;
                    break;

                case 13:
                    current.replayBufferedFrames = replay.Buffer.Frames.Count;
                    AddStep("回放-录制缓冲", current.replayBufferedFrames > 0 && driver.IsResultVisible,
                        $"isResultVisible={driver.IsResultVisible} bufferedFrames={current.replayBufferedFrames} runId={Session().Current.runId}",
                        Capture($"09_result_{current.venueKey}"));
                    current.replayActionVisible = replay.ShowReplayAction;
                    current.replayCameraPipAvailable = replay.CanToggleCameraPip;
                    current.replayActionLabel = replay.ReplayActionLabel;
                    current.replayAvailabilityNote = replay.ReplayAvailabilityNote;
                    AddStep("回放-入口可见性", current.replayActionVisible,
                        $"showReplayAction={current.replayActionVisible} label={current.replayActionLabel} cameraPip={current.replayCameraPipAvailable} note={current.replayAvailabilityNote}",
                        string.Empty);
                    if (current.replayActionVisible)
                    {
                        sink.BeginRun(current.venueKey);
                        replay.ReplayAction(Camera.main, null);
                        waitFrames = 900;
                    }
                    gate = 4;
                    stage = 14;
                    break;

                case 14:
                    current.replayExportStatus = replay.LastExportStatus;
                    if (replay.ReplayActionLabel == "Cancel Export" && waitFrames > 0) return;
                    current.replayExportedFrames = sink.FrameCount;
                    current.replayVideo = sink.OutputPath;
                    AddStep("可回放-导出", current.replayActionLabel == "Share Video" && sink.FrameCount > 0,
                        $"label={current.replayActionLabel} status={current.replayExportStatus} frames={sink.FrameCount} out={sink.OutputPath}",
                        Capture($"10_replay_ready_{current.venueKey}"));
                    waitFrames = 0;
                    report.venues.Add(current);
                    Debug.Log($"{LogTag} venue-done {current.venueKey} steps={current.steps.Count}");
                    venueIndex++;
                    stage = 0;
                    gate = 3;
                    if (venueIndex >= Venues.Length) stage = 90;
                    break;

                case 90:
                    driver.QuitToMenu();
                    gate = 3;
                    stage = 91;
                    break;

                case 91:
                    AddStep("结束-回到菜单", driver.IsInMenu, $"isInMenu={driver.IsInMenu}", string.Empty);
                    Complete();
                    break;
            }
        }

        private static RackRushSession Session() => driver.Session;

        private static void AddStep(string step, bool ok, string detail, string image)
        {
            if (current == null) return;
            var record = new StepRecord
            {
                step = step,
                reached = ok ? "是" : "否",
                detail = detail,
                image = image
            };
            current.steps.Add(record);
            Debug.Log($"{LogTag} {current.venueKey} {step} reached={record.reached} {detail} image={image}");
        }

        private static string Capture(string name)
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return string.Empty;

            int width, height;
            var scale = ShortSide / (float)Mathf.Min(Screen.width, Screen.height);
            width = Mathf.Max(64, Mathf.RoundToInt(Screen.width * scale));
            height = Mathf.Max(64, Mathf.RoundToInt(Screen.height * scale));

            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = targetCamera.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                targetCamera.targetTexture = rt;
                targetCamera.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply(false);
            }
            finally
            {
                targetCamera.targetTexture = previous;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
            }

            if (texture == null) return string.Empty;
            var file = $"{name}.jpg";
            var path = Path.Combine(outputDir, file);
            File.WriteAllBytes(path, texture.EncodeToJPG(85));
            UnityEngine.Object.DestroyImmediate(texture);
            return file;
        }

        private static void Complete()
        {
            finished = true;
            EditorApplication.update -= Tick;
            report.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            WriteDone(true, string.Empty);
            Debug.Log($"{LogTag} PROBE DONE venues={report.venues.Count}");
            EditorApplication.Exit(0);
        }

        private static void Abort(string reason)
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;
            report.aborted = true;
            report.abortReason = reason;
            if (current != null && !report.venues.Contains(current)) report.venues.Add(current);
            report.finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Debug.Log($"{LogTag} ABORT {reason}");
            WriteDone(false, reason);
            EditorApplication.Exit(4);
        }

        private static void WriteDone(bool ok, string reason)
        {
            TryWriteReport();
            var done = new StringBuilder();
            done.Append("{\"ok\":").Append(ok ? "true" : "false");
            done.Append(",\"reason\":\"").Append(Escape(reason)).Append("\"");
            done.Append(",\"venues\":").Append(report != null ? report.venues.Count : 0);
            done.Append(",\"finishedAt\":\"").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("\"}");
            File.WriteAllText(Path.Combine(outputDir, DoneFileName), done.ToString());
        }

        private static void TryWriteReport()
        {
            if (report == null) return;
            try
            {
                File.WriteAllText(Path.Combine(outputDir, "probe_report.json"), JsonUtility.ToJson(report, true));
            }
            catch (Exception error)
            {
                Debug.Log($"{LogTag} report-write-failed {error.Message}");
            }
        }

        private static string Escape(string value) => string.IsNullOrEmpty(value) ? string.Empty : value.Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ");

        private sealed class CaptureSink : IReplayFileExportSink
        {
            private readonly string root;
            private string runDir;
            private ExportSessionSpec spec;
            private ExportResult result = new ExportResult { outcome = ExportOutcome.Failed };

            public CaptureSink(string rootDirectory) { root = rootDirectory; }

            public int FrameCount { get; private set; }
            public string OutputPath { get; private set; } = string.Empty;
            public int ShareState => 0;

            public void BeginRun(string key)
            {
                FrameCount = 0;
                runDir = Path.Combine(root, key);
                Directory.CreateDirectory(runDir);
                OutputPath = runDir;
            }

            public bool BeginExport(ExportSessionSpec exportSpec)
            {
                spec = exportSpec;
                if (string.IsNullOrEmpty(runDir)) BeginRun("unknown");
                Directory.CreateDirectory(runDir);
                return true;
            }

            public bool SubmitVideoFrame(int frameIndex, double ptsSeconds, Texture2D composedRgb24Frame, bool pipWasIncluded, bool skeletonWasIncluded)
            {
                if (composedRgb24Frame == null) return false;
                try
                {
                    File.WriteAllBytes(Path.Combine(runDir, $"f{frameIndex:0000}.jpg"), composedRgb24Frame.EncodeToJPG(80));
                }
                catch (Exception error)
                {
                    Debug.Log($"{LogTag} frame-write-failed {error.Message}");
                    return false;
                }
                FrameCount++;
                return true;
            }

            public bool SubmitAudioSamples(float[] interleavedPcm, int sampleFrames, double ptsSeconds) => true;

            public ExportResult EndExport()
            {
                result.outcome = FrameCount > 0 ? ExportOutcome.Succeeded : ExportOutcome.Failed;
                result.outputFilePath = runDir;
                result.totalVideoFrames = FrameCount;
                result.totalAudioSamples = 0;
                result.errorReason = FrameCount > 0 ? string.Empty : "no-frames-written";
                return result;
            }

            public bool BeginFinishing() => true;

            public bool TryGetResult(out ExportResult value) { value = result; return true; }

            public void CancelExport() { }

            public bool ShareFile(string path) => false;
        }
    }
}
