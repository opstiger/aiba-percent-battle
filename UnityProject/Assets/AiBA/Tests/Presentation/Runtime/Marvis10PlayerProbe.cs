// MARVIS-10 runtime evidence probe. Only activates when the player is launched with
// -marvis10 -marvis10out <dir>; drives the shipped live flow per venue and records
// per-step facts plus screenshots and replay export frames.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    public static class Marvis10PlayerProbe
    {
        private const string LogTag = "[marvis10]";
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            var enabled = false;
            string outDir = null;
            string onlyKey = null;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-marvis10") enabled = true;
                else if (args[i] == "-marvis10out" && i + 1 < args.Length) outDir = args[i + 1];
                else if (args[i] == "-marvis10only" && i + 1 < args.Length) onlyKey = args[i + 1];
            }

            if (!enabled) return;
            Debug.Log($"{LogTag} boot out={outDir} screen={Screen.width}x{Screen.height} unity={Application.unityVersion}");
            var host = new GameObject("Marvis10Probe");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<Runner>().Init(string.IsNullOrEmpty(outDir) ? Application.persistentDataPath : outDir, onlyKey);
        }

        private sealed class Runner : MonoBehaviour
        {
            private string outputDir;
            private string onlyKey;
            private TrainingGymRackRushDriver driver;
            private VenuePresetManager venueManager;
            private RackRushCommandAdapter commands;
            private TrainingGymLiveReplayBridge replay;
            private CaptureSink sink;
            private readonly List<VenueRecord> venues = new List<VenueRecord>();
            private VenueRecord current;
            private bool aborted;
            private string abortReason = string.Empty;

            public void Init(string dir, string only)
            {
                outputDir = dir;
                onlyKey = only;
                Directory.CreateDirectory(outputDir);
                Application.runInBackground = true;
                AudioListener.volume = 0f;
                StartCoroutine(Run());
            }

            private IEnumerator Run()
            {
                yield return WaitForReferences(30f);
                if (driver == null || venueManager == null || commands == null || replay == null)
                {
                    aborted = true;
                    abortReason = $"references-missing driver={driver != null} venues={venueManager != null} commands={commands != null} replay={replay != null}";
                    Finish();
                    yield break;
                }

                sink = new CaptureSink(Path.Combine(outputDir, "replay-frames"));
                TrainingGymLiveReplayBridge.RegisterExportSink(() => sink);

                for (var i = 0; i < Venues.Length; i++)
                {
                    if (!string.IsNullOrEmpty(onlyKey) && Keys[i] != onlyKey) continue;

                    current = new VenueRecord
                    {
                        venueKey = Keys[i],
                        requestedKind = Venues[i].ToString()
                    };

                    driver.QuitToMenu();
                    yield return WaitUntil(() => driver.IsInMenu, 10f);
                    yield return new WaitForSeconds(0.4f);

                    venueManager.ApplyVenue(Venues[i]);
                    yield return new WaitForSeconds(0.4f);
                    current.activeKindAfterSwitch = venueManager.ActiveVenue.ToString();
                    current.venueIndexInMenu = (int)venueManager.ActiveVenue + 1;
                    current.venueLabel = venueManager.ActiveVenueLabel;
                    yield return Capture($"01_switch_{current.venueKey}");
                    AddStep("换场(菜单选场)", venueManager.ActiveVenue == Venues[i],
                        $"requested={current.requestedKind} active={current.activeKindAfterSwitch} label={current.venueLabel} index={current.venueIndexInMenu}/15",
                        $"01_switch_{current.venueKey}.jpg");

                    driver.SelectMode(GameModeKind.RackRushClassic);
                    yield return new WaitForSeconds(0.2f);
                    driver.StartInteractiveRun();
                    yield return WaitUntil(() => driver.Session.AcceptsInput && !driver.IsInMenu, 12f);
                    current.runIdAtStart = driver.Session.Current.runId;
                    yield return Capture($"02_start_{current.venueKey}");
                    AddStep("开局", driver.Session.AcceptsInput && !driver.IsInMenu && !driver.IsResultVisible,
                        $"isInMenu={driver.IsInMenu} acceptsInput={driver.Session.AcceptsInput} runId={current.runIdAtStart} level={driver.Session.Current.level} remainingTicks={driver.Session.Current.remainingTicks}",
                        $"02_start_{current.venueKey}.jpg");

                    yield return ShootOnce($"03_charge_{current.venueKey}", $"04_flight_{current.venueKey}", $"05_resolved_{current.venueKey}");
                    current.attempts = driver.Session.Attempts;
                    current.makes = driver.Session.Makes;

                    commands.RequestPause();
                    yield return new WaitForSeconds(0.3f);
                    current.ticksBeforePause = driver.Session.Current.remainingTicks;
                    yield return new WaitForSeconds(1.6f);
                    current.ticksAfterPauseAdvance = driver.Session.Current.remainingTicks;
                    yield return Capture($"06_paused_{current.venueKey}");
                    AddStep("暂停", driver.IsGameplayPaused && current.ticksBeforePause == current.ticksAfterPauseAdvance,
                        $"isGameplayPaused={driver.IsGameplayPaused} ticksBefore={current.ticksBeforePause} ticksAfter1.6s={current.ticksAfterPauseAdvance}",
                        $"06_paused_{current.venueKey}.jpg");

                    commands.RequestResume();
                    yield return new WaitForSeconds(0.8f);
                    yield return Capture($"07_resumed_{current.venueKey}");
                    AddStep("暂停-恢复", !driver.IsGameplayPaused && driver.Session.Current.remainingTicks < current.ticksAfterPauseAdvance,
                        $"isGameplayPaused={driver.IsGameplayPaused} remainingTicks={driver.Session.Current.remainingTicks}",
                        $"07_resumed_{current.venueKey}.jpg");

                    driver.RetryInteractiveRun();
                    yield return WaitUntil(() => driver.Session.Current.runId > current.runIdAtStart, 12f);
                    current.runIdAfterRetry = driver.Session.Current.runId;
                    yield return Capture($"08_retry_{current.venueKey}");
                    AddStep("重开", current.runIdAfterRetry > current.runIdAtStart && driver.Session.Current.totalScore == 0,
                        $"runIdBefore={current.runIdAtStart} runIdAfter={current.runIdAfterRetry} score={driver.Session.Current.totalScore} remainingTicks={driver.Session.Current.remainingTicks}",
                        $"08_retry_{current.venueKey}.jpg");

                    yield return ShootRoundToResult();
                    current.scoreAtResult = driver.Session.Current.totalScore;
                    current.replayBufferedFrames = replay.Buffer.Frames.Count;
                    yield return Capture($"09_result_{current.venueKey}");
                    AddStep("打完一局出结果", driver.IsResultVisible,
                        $"isResultVisible={driver.IsResultVisible} score={current.scoreAtResult} attempts={driver.Session.Attempts} makes={driver.Session.Makes} bufferedFrames={current.replayBufferedFrames}",
                        $"09_result_{current.venueKey}.jpg");

                    current.replayCameraPipAvailable = replay.CanToggleCameraPip;
                    current.replayActionLabel = replay.ReplayActionLabel;
                    current.replayAvailabilityNote = replay.ReplayAvailabilityNote;
                    current.replayActionVisible = replay.ShowReplayAction;
                    AddStep("回放入口", current.replayActionVisible,
                        $"showReplayAction={current.replayActionVisible} label={current.replayActionLabel} cameraPipToggle={current.replayCameraPipAvailable} note={current.replayAvailabilityNote}",
                        string.Empty);

                    if (current.replayActionVisible)
                    {
                        sink.BeginRun(current.venueKey);
                        replay.ReplayAction(CameraOf(), null);
                        yield return WaitUntil(() => replay.ReplayActionLabel != "Cancel Export", 90f);
                        yield return new WaitForSeconds(0.4f);
                        current.replayExportStatus = replay.LastExportStatus;
                        current.replayExportedFrames = sink.FrameCount;
                        current.replayVideo = sink.OutputPath;
                        yield return Capture($"10_replay_{current.venueKey}");
                        AddStep("可回放-导出", sink.FrameCount > 0 && replay.ReplayActionLabel != "Cancel Export",
                            $"labelAfter={replay.ReplayActionLabel} status={current.replayExportStatus} frames={sink.FrameCount} out={current.replayVideo}",
                            $"10_replay_{current.venueKey}.jpg");
                    }

                    venues.Add(current);
                    Debug.Log($"{LogTag} venue-done {current.venueKey} steps={current.steps.Count}");
                    current = null;
                    driver.QuitToMenu();
                    yield return new WaitForSeconds(0.5f);
                }

                driver.QuitToMenu();
                yield return new WaitForSeconds(0.5f);
                Finish();
            }

            private IEnumerator ShootOnce(string chargeShot, string flightShot, string resolvedShot)
            {
                var chargeHold = 0.55f;
                for (var attempt = 0; attempt < 4 && !commands.IsHoldingCharge; attempt++)
                {
                    commands.RequestBeginCharge();
                    yield return new WaitForSeconds(0.12f);
                }

                var charging = commands.IsHoldingCharge;
                yield return new WaitForSeconds(chargeHold);
                yield return Capture(chargeShot);
                AddStep("出手-蓄力", charging,
                    $"isHoldingCharge={commands.IsHoldingCharge} phase={driver.Session.Current.phase}",
                    chargeShot + ".jpg");

                commands.RequestRelease();
                yield return new WaitForSeconds(0.12f);
                yield return Capture(flightShot);
                AddStep("出手-飞行", driver.Session.BallInFlight || driver.Session.Current.phase == RackRushPhase.Flight,
                    $"ballInFlight={driver.Session.BallInFlight} phase={driver.Session.Current.phase}",
                    flightShot + ".jpg");

                yield return WaitUntil(() => !driver.Session.BallInFlight && driver.Session.Current.phase != RackRushPhase.Flight, 12f);
                yield return new WaitForSeconds(0.2f);
                yield return Capture(resolvedShot);
                AddStep("出手-出手判定", driver.Session.Attempts >= 1,
                    $"attempts={driver.Session.Attempts} makes={driver.Session.Makes} score={driver.Session.Current.totalScore} phase={driver.Session.Current.phase}",
                    resolvedShot + ".jpg");
            }

            private IEnumerator ShootRoundToResult()
            {
                var startedAt = Time.realtimeSinceStartup;
                var deadline = startedAt + 240f;
                current.ticksAtRoundStart = driver.Session.Current.remainingTicks;
                var nextLog = startedAt;

                while (!driver.IsResultVisible && Time.realtimeSinceStartup < deadline)
                {
                    if (driver.Session.AcceptsInput)
                    {
                        if (!commands.IsHoldingCharge) commands.RequestBeginCharge();
                        else
                        {
                            commands.RequestRelease();
                            commands.RequestBeginCharge();
                        }
                    }

                    if (Time.realtimeSinceStartup >= nextLog)
                    {
                        nextLog += 5f;
                        Debug.Log($"{LogTag} round-progress {current.venueKey} t={Time.realtimeSinceStartup - startedAt:0.0}s ticks={driver.Session.Current.remainingTicks} level={driver.Session.Current.level} phase={driver.Session.Current.phase} attempts={driver.Session.Attempts} makes={driver.Session.Makes} score={driver.Session.Current.totalScore} result={driver.IsResultVisible} paused={driver.IsGameplayPaused} inMenu={driver.IsInMenu}");
                    }

                    yield return new WaitForSeconds(0.4f);
                }

                if (commands.IsHoldingCharge) commands.RequestRelease();
                current.ticksAtRoundEnd = driver.Session.Current.remainingTicks;
                current.roundSeconds = Mathf.RoundToInt(Time.realtimeSinceStartup - startedAt);
                current.roundExitReason = driver.IsResultVisible ? "result-visible" : "timeout-240s";
                Debug.Log($"{LogTag} round-end {current.venueKey} reason={current.roundExitReason} seconds={current.roundSeconds} ticksStart={current.ticksAtRoundStart} ticksEnd={current.ticksAtRoundEnd} attempts={driver.Session.Attempts} makes={driver.Session.Makes} score={driver.Session.Current.totalScore}");
                yield return new WaitForSeconds(0.5f);
            }

            private IEnumerator WaitForReferences(float timeout)
            {
                var deadline = Time.realtimeSinceStartup + timeout;
                while (Time.realtimeSinceStartup < deadline)
                {
                    if (driver == null) driver = FindObjectOfType<TrainingGymRackRushDriver>();
                    if (venueManager == null) venueManager = FindObjectOfType<VenuePresetManager>();
                    if (commands == null) commands = FindObjectOfType<RackRushCommandAdapter>();
                    if (replay == null) replay = FindObjectOfType<TrainingGymLiveReplayBridge>();
                    if (driver != null && venueManager != null && commands != null && replay != null) yield break;
                    yield return null;
                }
            }

            private IEnumerator WaitUntil(Func<bool> condition, float timeout)
            {
                var deadline = Time.realtimeSinceStartup + timeout;
                while (Time.realtimeSinceStartup < deadline)
                {
                    if (condition()) yield break;
                    yield return new WaitForSeconds(0.1f);
                }
            }

            private Camera CameraOf()
            {
                var main = Camera.main;
                if (main != null) return main;
                var all = Camera.allCameras;
                Camera best = null;
                foreach (var candidate in all)
                {
                    if (!candidate.enabled || !candidate.gameObject.activeInHierarchy) continue;
                    if (best == null || candidate.depth > best.depth) best = candidate;
                }

                return best;
            }

            private IEnumerator Capture(string name)
            {
                var camera = CameraOf();
                if (camera == null) yield break;
                var width = Mathf.Max(160, Mathf.RoundToInt(Screen.width * (ShortSide / (float)Mathf.Min(Screen.width, Screen.height))));
                var height = Mathf.Max(160, Mathf.RoundToInt(Screen.height * (ShortSide / (float)Mathf.Min(Screen.width, Screen.height))));
                var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                var previous = camera.targetTexture;
                var previousActive = RenderTexture.active;
                Texture2D texture = null;
                try
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    RenderTexture.active = rt;
                    texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    texture.Apply(false);
                }
                finally
                {
                    camera.targetTexture = previous;
                    RenderTexture.active = previousActive;
                    RenderTexture.ReleaseTemporary(rt);
                }

                if (texture == null) yield break;
                File.WriteAllBytes(Path.Combine(outputDir, name + ".jpg"), texture.EncodeToJPG(85));
                Destroy(texture);
                yield return new WaitForEndOfFrame();
            }

            private void AddStep(string step, bool reached, string detail, string image)
            {
                current.steps.Add(new StepRecord
                {
                    step = step,
                    reached = reached ? "是" : "否",
                    detail = detail,
                    image = image
                });
                Debug.Log($"{LogTag} {current.venueKey} {step} reached={(reached ? "是" : "否")} {detail} image={image}");
            }

            private void Finish()
            {
                var report = new ProbeReport
                {
                    unityVersion = Application.unityVersion,
                    platform = Application.platform.ToString(),
                    isEditor = Application.isEditor,
                    screen = $"{Screen.width}x{Screen.height}",
                    startedAt = startStamp,
                    finishedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    aborted = aborted,
                    abortReason = abortReason,
                    note = "播放器构建 + Camera.Render 截图（IMGUI 菜单与 HUD 不进截图），回放导出帧写入 replay-frames/<venue>/。",
                    venues = venues
                };
                File.WriteAllText(Path.Combine(outputDir, "probe_report.json"), JsonUtility.ToJson(report, true));

                var done = new StringBuilder();
                done.Append("{\"ok\":").Append(aborted ? "false" : "true");
                done.Append(",\"reason\":\"").Append(abortReason ?? string.Empty).Append("\"");
                done.Append(",\"venues\":").Append(venues.Count).Append("}");
                File.WriteAllText(Path.Combine(outputDir, "flow_done.json"), done.ToString());
                Debug.Log($"{LogTag} PROBE DONE venues={venues.Count} aborted={aborted}");
                Application.Quit(aborted ? 3 : 0);
            }

            private readonly string startStamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private sealed class CaptureSink : IReplayFileExportSink
        {
            private readonly string root;
            private string runDir = string.Empty;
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

        [Serializable]
        public class StepRecord
        {
            public string step;
            public string reached;
            public string detail;
            public string image;
        }

        [Serializable]
        public class VenueRecord
        {
            public string venueKey;
            public string venueLabel;
            public int venueIndexInMenu;
            public string requestedKind;
            public string activeKindAfterSwitch;
            public long runIdAtStart;
            public long runIdAfterRetry;
            public int attempts;
            public int makes;
            public int scoreAtResult;
            public int ticksBeforePause = -1;
            public int ticksAfterPauseAdvance = -1;
            public int replayBufferedFrames;
            public int ticksAtRoundStart;
            public int ticksAtRoundEnd;
            public int roundSeconds;
            public string roundExitReason;
            public bool replayActionVisible;
            public bool replayCameraPipAvailable;
            public string replayActionLabel;
            public string replayAvailabilityNote;
            public string replayExportStatus;
            public int replayExportedFrames;
            public string replayVideo;
            public List<StepRecord> steps = new List<StepRecord>();
        }

        [Serializable]
        public class ProbeReport
        {
            public string unityVersion;
            public string platform;
            public bool isEditor;
            public string screen;
            public string startedAt;
            public string finishedAt;
            public string note;
            public bool aborted;
            public string abortReason;
            public List<VenueRecord> venues = new List<VenueRecord>();
        }
    }
}
