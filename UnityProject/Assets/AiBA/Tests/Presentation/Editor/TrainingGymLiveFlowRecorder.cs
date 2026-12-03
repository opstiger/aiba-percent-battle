using System;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Records real Unity Metal GPU frames of the wired TrainingGym live Classic session:
    /// Start Menu -> Start Run 1 -> Charge & Swish (+2) -> Early Miss -> Result Page -> Retry (Run 2).
    /// Entry: -executeMethod AiBA.Tests.Presentation.TrainingGymLiveFlowRecorder.Run
    /// </summary>
    [InitializeOnLoad]
    public static class TrainingGymLiveFlowRecorder
    {
        private const string ArmedKey = "AiBA.LiveFlowRecorder.Armed";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private static bool recorded;
        private static double deadline;

        static TrainingGymLiveFlowRecorder()
        {
            if (SessionState.GetBool(ArmedKey, false)) Watch();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ArmedKey, true);
            recorded = false;
            Watch();
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            deadline = EditorApplication.timeSinceStartup + 60;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("LiveFlowRecorder timed out");
                if (!EditorApplication.isPlaying || recorded) return;

                var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
                var rackVisual = UnityEngine.Object.FindFirstObjectByType<BallRackStockVisual>();
                if (driver == null || rig == null) return;

                recorded = true;
                AudioListener.volume = 0f;
                Time.timeScale = 0f;

                RecordSequence(driver, rig, rackVisual);
                Finish(true, "Recorded live Start -> Shot -> Result -> Retry frames");
            }
            catch (Exception ex)
            {
                Finish(false, ex.ToString());
            }
        }

        private static void RecordSequence(TrainingGymRackRushDriver driver, TrainingGymCameraRig rig, BallRackStockVisual rackVisual)
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/uni-03-live/frames"));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var cam = Camera.main;
            rig.SetCameraPreset(GymCameraPreset.Match);
            var commands = driver.GetComponent<RackRushCommandAdapter>();
            var presenter = driver.GetComponent<RackRushScenePresenter>();

            int w = 960, h = 588;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            var metaLog = new StringBuilder();
            int frameIdx = 0;

            void CaptureFrame(string stageLabel)
            {
                if (rackVisual != null) rackVisual.SyncStock();
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"frame_{frameIdx:D4}.png"), tex.EncodeToPNG());
                var s = driver.Session;
                metaLog.AppendLine($"{frameIdx:D4}|{stageLabel}|run={s.Current.runId}|score={s.Current.totalScore}|timer={s.Current.remainingTicks / 60f:F1}|stock={s.RackStock}|charge={s.Charge01 * 100:F0}%|menu={driver.IsInMenu}|result={driver.IsResultVisible}");
                frameIdx++;
            }

            void StepAndCapture(int totalTicks, int ticksPerFrame, string stageLabel)
            {
                int left = totalTicks;
                while (left > 0)
                {
                    int step = Mathf.Min(ticksPerFrame, left);
                    driver.Advance(step / 60.0);
                    left -= step;
                    CaptureFrame(stageLabel);
                }
            }

            try
            {
                // 1. Start Menu (15 frames @ 20fps = 0.75s)
                for (int i = 0; i < 15; i++) CaptureFrame("START MENU (Indoor Top-of-Key Classic)");

                // 2. Click Start -> Run 1 Ready (10 frames)
                driver.StartInteractiveRun();
                for (int i = 0; i < 10; i++) CaptureFrame("RUN 1 STARTED · L1 30.0s · Stock 4");

                // 3. Shot 1: Charge 41 ticks (ideal power ~74%) -> Release -> Swish (+2 PTS)
                commands.RequestBeginCharge();
                StepAndCapture(41, 3, "SHOT 1 CHARGING (Ideal Sweet Zone)");
                commands.RequestRelease();
                StepAndCapture(120, 3, "SHOT 1 IN FLIGHT -> SWISH +2 PTS");

                // 4. Shot 2: Early release (miss) showing rack stock depletion
                commands.RequestBeginCharge();
                StepAndCapture(2, 2, "SHOT 2 EARLY CHARGE");
                commands.RequestRelease();
                StepAndCapture(110, 3, "SHOT 2 EARLY MISS · Stock Updated");

                // 5. Fast-forward to timeout -> Result Page (25 frames = 1.25s)
                driver.Advance(30.0);
                if (!driver.IsResultVisible) throw new InvalidOperationException("Expected ResultVisible after timeout");
                for (int i = 0; i < 25; i++) CaptureFrame("RESULT PAGE · Score 2 PTS (1/2 Made)");

                // 6. Click Retry -> Clean Run 2 (25 frames = 1.25s)
                driver.RetryInteractiveRun();
                if (driver.IsResultVisible || driver.Session.Current.runId != 2 || driver.Session.Current.totalScore != 0)
                    throw new InvalidOperationException("Expected clean Run 2 after Retry");
                for (int i = 0; i < 25; i++) CaptureFrame("RETRY -> CLEAN RUN 2 · Score 0 · 30.0s · Stock 4");

                File.WriteAllText(Path.Combine(outDir, "frames_meta.txt"), metaLog.ToString());
                Debug.Log($"[AiBA][UNI-03-REC] Captured {frameIdx} frames to {outDir}");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void Finish(bool ok, string msg)
        {
            EditorApplication.update -= Tick;
            SessionState.EraseBool(ArmedKey);
            if (ok) Debug.Log("[AiBA][UNI-03-REC] PASS " + msg);
            else Debug.LogError("[AiBA][UNI-03-REC] " + msg);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
