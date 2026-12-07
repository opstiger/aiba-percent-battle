using System;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures live Classic Rack Rush release poses for the four QD-15 shooters
    /// (star30 procedural, jean / nvidia23 / star1 motion packs) at 720x1280 front and side views.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Qd15ShotClipCapture.Run
    /// </summary>
    [InitializeOnLoad]
    public static class Qd15ShotClipCapture
    {
        private const string ArmedKey = "AiBA.Qd15ShotClipCapture.Armed";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string BootSeenPref = "aiba_boot_shot_seen";

        private static readonly (string id, int index)[] Shooters =
        {
            ("jean", 2),
            ("nvidia23", 1),
            ("star1", 4),
            ("star30", 0)
        };

        private enum Step { Warmup, WarmupRelease, Picker, Charging, Releasing, Following, Cooldown, Done }

        private static Step step;
        private static int shooterIdx;
        private static int releaseCountBefore;
        private static int releaseTick;
        private static bool chargeRequested;
        private static double deadline;
        private static bool introCleared;
        private static RenderTexture rt;
        private static Texture2D readback;
        private static Camera cam;
        private static TrainingGymCameraRig rig;
        private static TrainingGymRackRushDriver driver;
        private static RackRushScenePresenter presenter;
        private static RackRushCommandAdapter commands;
        private static PlayerRosterSwitcher roster;
        private static MotionPackPlaybackDriver motionDriver;
        private static string outDir;
        private static readonly StringBuilder Meta = new StringBuilder();
        private static int previousBootSeen;
        private static double lastDiag;

        static Qd15ShotClipCapture()
        {
            if (SessionState.GetBool(ArmedKey, false)) Watch();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ArmedKey, true);
            SessionState.SetInt(ArmedKey + ".BootSeen", PlayerPrefs.GetInt(BootSeenPref, 0));
            step = Step.Warmup;
            shooterIdx = 0;
            introCleared = false;
            chargeRequested = false;
            Meta.Clear();
            Watch();
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            deadline = EditorApplication.timeSinceStartup + 180;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException($"QD-15 capture timed out at step {step} shooter {Shooters[Math.Min(shooterIdx, Shooters.Length - 1)].id}");
                if (!EditorApplication.isPlaying) return;

                if (driver == null)
                {
                    driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                    rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
                    if (driver == null || rig == null) return;
                    presenter = driver.GetComponent<RackRushScenePresenter>();
                    commands = driver.GetComponent<RackRushCommandAdapter>();
                    roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>();
                    motionDriver = UnityEngine.Object.FindFirstObjectByType<MotionPackPlaybackDriver>();
                    cam = Camera.main;
                    if (presenter == null || commands == null || roster == null || cam == null)
                        throw new InvalidOperationException("QD-15 capture is missing driver/presenter/commands/roster/camera");
                    AudioListener.volume = 0f;
                    outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/qd-15"));
                    if (Directory.Exists(outDir))
                    {
                        foreach (var f in Directory.GetFiles(outDir, "*.png")) File.Delete(f);
                    }
                    Directory.CreateDirectory(outDir);
                    rt = new RenderTexture(720, 1280, 24, RenderTextureFormat.ARGB32);
                    readback = new Texture2D(720, 1280, TextureFormat.RGB24, false);
                    previousBootSeen = PlayerPrefs.GetInt(BootSeenPref, 0);
                    rig.SetCameraPreset(GymCameraPreset.Front);
                }

                if (!introCleared)
                {
                    var intro = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
                    if (intro != null && intro.IsRunning) intro.SkipIntro();
                    introCleared = true;
                    return;
                }

                var session = driver.Session;
                var snap = session.Current;
                var current = Shooters[shooterIdx];

                if (EditorApplication.timeSinceStartup - lastDiag > 1.0 && step != Step.Done)
                {
                    lastDiag = EditorApplication.timeSinceStartup;
                    Debug.Log($"[QD-15] diag step={step} id={current.id} run={snap.runId} tick={snap.tick} cmdTick={commands.CurrentTick} phase={snap.phase} canShoot={session.CanShoot} inMenu={driver.IsInMenu} active={commands.IsSessionActive} hold={commands.IsHoldingCharge} charge={session.Charge01 * 100:F1} ideal={session.CurrentIdealPower:F1}");
                }

                switch (step)
                {
                    case Step.Warmup:
                        if (snap.runId == 0 || snap.phase == AiBA.Contracts.RackRushPhase.Finished)
                        {
                            driver.StartInteractiveRun();
                            return;
                        }
                        if (snap.phase == AiBA.Contracts.RackRushPhase.Charging || session.Charge01 > 0.001 || session.ReleasePending)
                        {
                            if (snap.phase == AiBA.Contracts.RackRushPhase.Charging && session.Charge01 >= 0.25)
                            {
                                commands.RequestRelease();
                                step = Step.WarmupRelease;
                            }
                            return;
                        }
                        if (!session.CanShoot) return;
                        if (!commands.IsHoldingCharge)
                            commands.RequestBeginCharge();
                        break;

                    case Step.WarmupRelease:
                        if (session.CanShoot)
                        {
                            Meta.AppendLine("warmup shot complete");
                            step = Step.Picker;
                        }
                        break;

                    case Step.Picker:
                        if (session.Current.runId == 0 || snap.phase == AiBA.Contracts.RackRushPhase.Finished)
                            driver.StartInteractiveRun();
                        roster.SelectPlayer(current.index);
                        chargeRequested = false;
                        Meta.AppendLine($"pick {current.id} index={current.index}");
                        step = Step.Charging;
                        deadline = EditorApplication.timeSinceStartup + 30;
                        break;

                    case Step.Charging:
                        if (snap.phase == AiBA.Contracts.RackRushPhase.Charging ||
                            session.Charge01 > 0.001 || session.ReleasePending)
                        {
                            if (!session.ReleasePending && session.Charge01 * 100.0 >= session.CurrentIdealPower * 0.92)
                            {
                                CaptureBoth(current.id, "charge");
                                releaseCountBefore = presenter.BallReleasedTriggerCount;
                                commands.RequestRelease();
                                step = Step.Releasing;
                                deadline = EditorApplication.timeSinceStartup + 10;
                            }
                            return;
                        }
                        if (!session.CanShoot) return;
                        if (!commands.IsHoldingCharge)
                        {
                            commands.RequestBeginCharge();
                            return;
                        }
                        break;

                    case Step.Releasing:
                        if (presenter.BallReleasedTriggerCount > releaseCountBefore)
                        {
                            releaseTick = snap.tick;
                            step = Step.Following;
                        }
                        break;

                    case Step.Following:
                        float afterRelease = (snap.tick - releaseTick) / 60f;
                        if (afterRelease < 0.03f) return;
                        CaptureBoth(current.id, "release");
                        Meta.AppendLine($"capture {current.id} afterRelease={afterRelease:F3}s chargeTick={releaseTick} clip={motionDriver?.ShotClipPlayerId} driving={motionDriver?.IsDrivingShotClip}");
                        step = Step.Cooldown;
                        deadline = EditorApplication.timeSinceStartup + 15;
                        break;

                    case Step.Cooldown:
                        if (!session.CanShoot) return;
                        shooterIdx++;
                        if (shooterIdx >= Shooters.Length)
                        {
                            step = Step.Done;
                            Finish(true);
                        }
                        else
                        {
                            step = Step.Picker;
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Finish(false, ex.ToString());
            }
        }

        private static void CaptureBoth(string id, string stage)
        {
            rig.SetCameraPreset(GymCameraPreset.Front);
            Capture(Path.Combine(outDir, $"qd15_{id}_{stage}_front.png"));
            rig.SetCameraPreset(GymCameraPreset.SideClear);
            Capture(Path.Combine(outDir, $"qd15_{id}_{stage}_side.png"));
            rig.SetCameraPreset(GymCameraPreset.Front);
        }

        private static void Capture(string path)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            readback.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            readback.Apply();
            File.WriteAllBytes(path, readback.EncodeToPNG());
            RenderTexture.active = null;
        }

        private static void Finish(bool ok, string msg = null)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(ArmedKey);
            if (ok)
            {
                PlayerPrefs.SetInt(BootSeenPref, previousBootSeen);
                PlayerPrefs.Save();
            }
            if (rt != null)
            {
                if (cam != null) cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                rt = null;
            }
            if (readback != null)
            {
                UnityEngine.Object.DestroyImmediate(readback);
                readback = null;
            }
            if (ok)
            {
                File.WriteAllText(Path.Combine(outDir, "capture_meta.txt"), Meta.ToString());
                Debug.Log("[QD-15] PASS four-shooter release capture");
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[QD-15] " + msg);
                EditorApplication.Exit(1);
            }
        }
    }
}
