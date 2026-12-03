using System;
using System.IO;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// UNI-02 automated presentation & idempotency verification.
    /// Entry: -executeMethod AiBA.Tests.Presentation.RackRushPresentationCheck.Run
    /// Proves:
    /// 1. CTR-01 sample drives TrainingGym FlightBasketball trajectory, score, timer, and level state.
    /// 2. Duplicate notices, duplicate/out-of-order snapshots, and stale-run messages never re-drive visuals.
    /// 3. Renders verification frames at flight apex (tick 60) and swish resolution (tick 108).
    /// </summary>
    public static class RackRushPresentationCheck
    {
        private const string GymScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);

            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            var replayer = UnityEngine.Object.FindFirstObjectByType<RackRushSampleReplayer>();
            Require(presenter != null, "RackRushScenePresenter missing in TrainingGym.unity");
            Require(replayer != null, "RackRushSampleReplayer missing in TrainingGym.unity");
            Require(presenter.FlightBallTransform != null, "FlightBallTransform not wired in TrainingGym.unity");
            Require(replayer.LoadDefaultSample(), "Failed to load rack-rush-contract-v0.1.0.json");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/unity-verify"));
            Directory.CreateDirectory(outDir);
            var cam = Camera.main;

            // 1. Start replay (runId = 1)
            replayer.StartReplay();
            Require(presenter.ActiveRunId == 1, "activeRunId == 1");
            Require(presenter.Level == 1 && presenter.TotalScore == 0 && presenter.Phase == RackRushPhase.Ready, "initial state");
            Require(!presenter.FlightBallTransform.gameObject.activeSelf, "flight ball hidden before release");

            // 2. Advance to release (tick 30)
            replayer.AdvanceToTick(30f);
            Require(presenter.Phase == RackRushPhase.Flight, "phase == Flight at tick 30");
            Require(presenter.BallReleasedTriggerCount == 1, "BallReleased triggered once");
            Require(presenter.FlightBallTransform.gameObject.activeSelf, "flight ball visible at release");
            NearVec(presenter.FlightBallTransform.position, new Vector3(0f, 2.60f, -0.96f), 0.005f, "release ball pos");

            // 3. Advance to mid-flight apex (tick 60) and capture visual frame
            replayer.AdvanceToTick(60f);
            NearVec(presenter.FlightBallTransform.position, new Vector3(0f, 4.5411f, -3.8543f), 0.005f, "apex ball pos");
            if (cam != null)
            {
                cam.fieldOfView = 60f;
                cam.transform.position = new Vector3(0f, 3.05f, 4.35f);
                cam.transform.LookAt(new Vector3(0f, 2.55f, -8.0f), Vector3.up);
                CaptureCamera(cam, 1152, 704, Path.Combine(outDir, "uni02_sample_flight_apex.png"));
            }

            // 4. Advance to ShotResolved (tick 108): swish +2 pts
            replayer.AdvanceToTick(108f);
            Require(presenter.TotalScore == 2, "totalScore == 2");
            Require(presenter.Level == 1, "level == 1");
            Require(Mathf.Abs(presenter.RemainingSeconds - (1692f / 60f)) < 0.001f, "remainingSeconds == 28.2");
            Require(presenter.Phase == RackRushPhase.WaitingForBall, "phase == WaitingForBall");
            Require(presenter.ShotResolvedTriggerCount == 1, "ShotResolved triggered once");
            Require(presenter.LastShotMade && presenter.LastShotPoints == 2, "made +2 pts");
            Vector3 resolvedBallPos = presenter.FlightBallTransform.position;
            NearVec(resolvedBallPos, new Vector3(0f, 2.5813f, -8.1084f), 0.005f, "resolved ball pos");
            if (cam != null)
            {
                CaptureCamera(cam, 1152, 704, Path.Combine(outDir, "uni02_sample_swish_score.png"));
            }

            // 5. Idempotency proof: duplicate notices & duplicate/out-of-order snapshots MUST be ignored
            var sample = replayer.LoadedSample;
            Require(!presenter.TryApplyNotice(sample.events[0]), "reject duplicate BallReleased (seq 1)");
            Require(!presenter.TryApplyNotice(sample.events[1]), "reject duplicate ShotResolved (seq 2)");
            Require(!presenter.TryApplySnapshot(sample.snapshots[3]), "reject out-of-order snapshot (tick 45)");
            Require(!presenter.TryApplySnapshot(sample.snapshots[6]), "reject duplicate snapshot (tick 108)");

            Require(presenter.BallReleasedTriggerCount == 1, "BallReleased trigger count stayed 1");
            Require(presenter.ShotResolvedTriggerCount == 1, "ShotResolved trigger count stayed 1");
            Require(presenter.TotalScore == 2, "score unchanged after duplicates");
            Require(presenter.IgnoredNoticeCount == 2, "ignored 2 duplicate notices");
            Require(presenter.IgnoredSnapshotCount == 2, "ignored 2 duplicate/out-of-order snapshots");
            NearVec(presenter.FlightBallTransform.position, resolvedBallPos, 0.0001f, "ball position did not jump back");

            // 6. Retry / stale-run proof: BeginRun(2) rejects late run-1 notices & snapshots
            Require(!presenter.BeginRun(1), "reject non-increasing runId");
            Require(presenter.BeginRun(2, 60), "accept retry runId 2");
            Require(!presenter.TryApplyNotice(sample.events[1]), "reject late run-1 ShotResolved");
            Require(!presenter.TryApplySnapshot(sample.snapshots[6]), "reject late run-1 snapshot");
            Require(presenter.TotalScore == 0 && presenter.ShotResolvedTriggerCount == 0, "run-2 state clean after stale run-1 messages");

            Debug.Log("[AiBA][UNI-02] PASS sample playback (release -> apex -> swish +2), duplicate/out-of-order rejection, and retry stale-run isolation");
        }

        private static void CaptureCamera(Camera cam, int w, int h, string filePath)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void NearVec(Vector3 actual, Vector3 expected, float tol, string name)
        {
            if (Vector3.Distance(actual, expected) > tol)
                throw new InvalidOperationException($"[AiBA][UNI-02] {name}: actual={actual} expected={expected}");
        }

        private static void Require(bool predicate, string name)
        {
            if (!predicate)
                throw new InvalidOperationException("[AiBA][UNI-02] " + name);
        }
    }
}
