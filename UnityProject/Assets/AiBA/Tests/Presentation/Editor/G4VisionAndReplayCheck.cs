using System;
using System.IO;
using AiBA.Contracts;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Automated verification for UNI-04 (motion guide state machine, collapse privacy,
    /// tracking-loss auto-expand, touch fallback) and UNI-05 (deterministic replay camera,
    /// skeleton overlay, PIP privacy toggle, and INativeExportSink frame/audio handoff).
    /// Entry: -executeMethod AiBA.Tests.Presentation.G4VisionAndReplayCheck.Run
    /// </summary>
    public static class G4VisionAndReplayCheck
    {
        private sealed class MockNativeExportSink : INativeExportSink
        {
            public ExportSessionSpec Spec;
            public int VideoFrames;
            public int AudioSampleFrames;
            public int PipIncludedFrames;
            public int SkeletonIncludedFrames;

            public bool BeginExport(ExportSessionSpec spec)
            {
                Spec = spec;
                VideoFrames = 0;
                AudioSampleFrames = 0;
                PipIncludedFrames = 0;
                SkeletonIncludedFrames = 0;
                return true;
            }

            public bool SubmitVideoFrame(int frameIndex, double ptsSeconds, Texture2D composedRgb24Frame, bool pipWasIncluded, bool skeletonWasIncluded)
            {
                if (composedRgb24Frame == null || composedRgb24Frame.width != Spec.width || composedRgb24Frame.height != Spec.height)
                    return false;
                VideoFrames++;
                if (pipWasIncluded) PipIncludedFrames++;
                if (skeletonWasIncluded) SkeletonIncludedFrames++;
                return true;
            }

            public bool SubmitAudioSamples(float[] interleavedPcm, int sampleFrames, double ptsSeconds)
            {
                if (interleavedPcm == null || interleavedPcm.Length != sampleFrames * Spec.audioChannels)
                    return false;
                AudioSampleFrames += sampleFrames;
                return true;
            }

            public ExportResult EndExport()
            {
                return new ExportResult
                {
                    outcome = ExportOutcome.Succeeded,
                    outputFilePath = "mock://replay.mp4",
                    totalVideoFrames = VideoFrames,
                    totalAudioSamples = AudioSampleFrames
                };
            }
        }

        public static void Run()
        {
            VerifyUni04VisionStateMachine();
            VerifyUni05ReplayAndExportContract();
            VerifyNat03PersistenceSandboxContract();
            Debug.Log("[AiBA][G4][UNI-04+UNI-05+NAT-03] PASS vision guide states, collapse privacy, deterministic replay, native export contract, and sandbox persistence invariants");
        }

        private static void VerifyUni04VisionStateMachine()
        {
            // Web Rack Rush reference uses a fixed 88% wide lower zone and a 32% release line.
            Require(HandShotZones.InCharge(new Vector2(.06f, .65f)) &&
                HandShotZones.InCharge(new Vector2(.94f, 1f)) &&
                !HandShotZones.InCharge(new Vector2(.5f, .649f)) &&
                !HandShotZones.InCharge(new Vector2(.95f, .8f)) && !HandShotZones.InCharge(null),
                "charge bounds match the yellow zone with no torso sample");
            Require(HandShotZones.InRelease(new Vector2(.96f, .32f)) &&
                !HandShotZones.InRelease(new Vector2(.2f, .321f)) && !HandShotZones.InRelease(null),
                "the green boundary spans the full preview");
            var model = new VisionStateModel();
            var sampleSkeleton = MakeSampleSkeleton();

            // 1. PermissionDenied must force-expand & disable PIP export
            model.SetCollapsedPreference(true);
            model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.PermissionDenied });
            Require(model.IsForceExpanded && !model.IsPanelCollapsed && !model.ShouldExportCameraPip,
                "PermissionDenied must force-expand and disable PIP export");

            // 2. Touch fallback transition
            model.TriggerTouchFallback();
            Require(model.State == VisionSessionState.TouchFallback && !model.ShouldExportCameraPip, "TouchFallback state");

            // 3. Initializing & Calibrating force-expand
            model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.Initializing });
            Require(model.IsForceExpanded, "Initializing force-expands");
            model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.Calibrating, calibrationProgress01 = 0.65f });
            Require(model.IsForceExpanded && Mathf.Abs(model.CalibrationProgress01 - 0.65f) < 0.001f, "Calibrating force-expands");

            // 4. TrackingActive respects user collapsed 16x96 strip & hides PIP while preserving skeleton
            model.ApplySample(new VisionTelemetrySample
            {
                state = VisionSessionState.TrackingActive,
                motionPhase = VisionMotionPhase.Charging,
                trackingConfidence01 = 0.92f,
                skeletonPoints = sampleSkeleton
            });
            Require(model.IsPanelCollapsed, "TrackingActive collapses to 16x96 strip when preferred");
            Require(!model.ShouldExportCameraPip && model.ShouldExportSkeleton,
                "Collapsed strip must omit face PIP from export while preserving skeleton");

            // Expanding enables PIP export
            model.SetCollapsedPreference(false);
            Require(!model.IsPanelCollapsed && model.ShouldExportCameraPip && model.ShouldExportSkeleton,
                "Expanded TrackingActive enables both PIP and skeleton");

            // 5. TrackingLost MUST auto force-expand even if user had collapsed strip
            model.SetCollapsedPreference(true);
            model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.TrackingLost, trackingConfidence01 = 0f });
            Require(model.IsForceExpanded && !model.IsPanelCollapsed && !model.ShouldExportCameraPip,
                "TrackingLost must auto-expand panel");

            model.ApplySample(new VisionTelemetrySample
            {
                state = VisionSessionState.TrackingActive,
                motionPhase = VisionMotionPhase.Ready,
                trackingConfidence01 = 0.94f,
                skeletonPoints = sampleSkeleton
            });
            Require(model.IsPanelCollapsed && !model.IsForceExpanded && model.ShouldExportSkeleton &&
                !model.ShouldExportCameraPip && model.MotionPhase == VisionMotionPhase.Ready,
                "reacquiring hands must restore tracking and the preferred panel without reporting a shot");

            model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.PermissionDenied });
            Require(model.IsForceExpanded && !model.ShouldExportCameraPip,
                "permission denial after tracking must disable the preview and show recovery guidance");
            model.TriggerTouchFallback();
            Require(model.State == VisionSessionState.TouchFallback && model.TrackingConfidence01 == 0f,
                "touch fallback must clear tracking confidence after permission loss");
        }

        private static void VerifyUni05ReplayAndExportContract()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            Require(cam != null && presenter != null && presenter.FlightBallTransform != null, "TrainingGym camera & flight ball");

            string samplePath = Path.Combine(Application.dataPath, "..", "TestData", "rack-rush-contract-v0.1.0.json");
            var payload = JsonUtility.FromJson<RackRushSamplePayload>(File.ReadAllText(samplePath));
            var skeleton = MakeSampleSkeleton();

            // Record same fixed run twice -> verify deterministic bit-for-bit equality
            var bufA = RecordBuffer(payload, skeleton);
            var bufB = RecordBuffer(payload, skeleton);
            Require(bufA.Frames.Count == bufB.Frames.Count && bufA.Frames.Count == payload.snapshots.Length, "deterministic frame count");
            for (int i = 0; i < bufA.Frames.Count; i++)
            {
                Require(bufA.Frames[i].tick == bufB.Frames[i].tick &&
                        bufA.Frames[i].totalScore == bufB.Frames[i].totalScore &&
                        bufA.Frames[i].ballPosition == bufB.Frames[i].ballPosition,
                    $"deterministic replay frame {i}");
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/g4-uni04-05"));
            Directory.CreateDirectory(outDir);

            var compGo = new GameObject("TempReplayCompositor");
            var compositor = compGo.AddComponent<ReplayOverlayCompositor>();
            try
            {
                // Pass A: PIP ON + Skeleton ON
                var sinkOn = new MockNativeExportSink();
                var specOn = new ExportSessionSpec
                {
                    width = 640, height = 392, fps = 30,
                    audioSampleRateHz = 48000, audioChannels = 2,
                    includeCameraPip = true, includeSkeletonOverlay = true,
                    runId = 1, level = 1, finalScore = 2, makes = 1, attempts = 1
                };
                var resOn = compositor.ExportReplay(cam, presenter.FlightBallTransform, bufA, specOn, sinkOn, (idx, tex) =>
                {
                    if (idx == bufA.Frames.Count - 1)
                    {
                        Require(tex.GetPixel(22, 62).r > 0.9f && tex.GetPixel(22, 62).b > 0.9f,
                            "camera pixels are written to the composed replay");
                        File.WriteAllBytes(Path.Combine(outDir, "replay_pip_on.png"), tex.EncodeToPNG());
                    }
                });
                Require(resOn.outcome == ExportOutcome.Succeeded && sinkOn.VideoFrames == bufA.Frames.Count &&
                        sinkOn.PipIncludedFrames == bufA.Frames.Count && sinkOn.SkeletonIncludedFrames == bufA.Frames.Count &&
                        sinkOn.AudioSampleFrames == bufA.Frames.Count * (48000 / 30),
                    "PIP ON export contract");

                // Pass B: PIP OFF (privacy collapsed) + Skeleton ON
                var sinkOff = new MockNativeExportSink();
                var specOff = specOn;
                specOff.includeCameraPip = false;
                var resOff = compositor.ExportReplay(cam, presenter.FlightBallTransform, bufA, specOff, sinkOff, (idx, tex) =>
                {
                    if (idx == bufA.Frames.Count - 1)
                    {
                        Require(tex.GetPixel(22, 62).r < 0.5f, "camera pixels are absent from the privacy export");
                        File.WriteAllBytes(Path.Combine(outDir, "replay_pip_off_skeleton_only.png"), tex.EncodeToPNG());
                    }
                });
                Require(resOff.outcome == ExportOutcome.Succeeded && sinkOff.VideoFrames == bufA.Frames.Count &&
                        sinkOff.PipIncludedFrames == 0 && sinkOff.SkeletonIncludedFrames == bufA.Frames.Count,
                    "PIP OFF privacy export contract");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(compGo);
            }
        }

        private static ReplayRecordingBuffer RecordBuffer(RackRushSamplePayload payload, Vector2[] skeleton)
        {
            var buf = new ReplayRecordingBuffer();
            var camera = new Color32[ReplayRecordingBuffer.CameraWidth * ReplayRecordingBuffer.CameraHeight];
            Array.Fill(camera, new Color32(255, 22, 255, 255));
            buf.BeginRecording(1, payload.ticksPerSecond);
            for (int i = 0; i < payload.snapshots.Length; i++)
            {
                var snap = payload.snapshots[i];
                bool isSwish = snap.totalScore > 0;
                buf.RecordSnapshot(snap, isSwish, skeleton, camera);
            }
            return buf;
        }

        private static Vector2[] MakeSampleSkeleton()
        {
            return new[]
            {
                new Vector2(0.50f, 0.72f), // 0: neck/chest
                new Vector2(0.62f, 0.68f), // 1: right shoulder
                new Vector2(0.72f, 0.80f), // 2: right elbow
                new Vector2(0.68f, 0.92f), // 3: right wrist
                new Vector2(0.38f, 0.68f), // 4: left shoulder
                new Vector2(0.30f, 0.76f), // 5: left elbow
                new Vector2(0.42f, 0.86f), // 6: left wrist
                new Vector2(0.50f, 0.45f), // 7: mid torso
                new Vector2(0.50f, 0.22f)  // 8: hips
            };
        }

        private static void VerifyNat03PersistenceSandboxContract()
        {
            string file = Path.Combine(Path.GetTempPath(), "aiba-g4-" + Guid.NewGuid().ToString("N") + ".json");
            try { VerifyNat03PersistentRoundTrip(file); }
            finally { if (File.Exists(file)) File.Delete(file); }
        }

        private static void VerifyNat03PersistentRoundTrip(string file)
        {
            File.WriteAllText(file, "{\"schemaVersion\":1,\"playerId\":\"usr-42\",\"bestRackRushScore\":24,\"totalRuns\":3}");
            var store = new LocalSandboxPersistenceStore(LeaderboardEnvironment.Sandbox, isTestBuild: true, savePath: file);

            // 1. Legacy v1 JSON schema upgrade preserves player profile & best score
            bool migrated = store.MigrateFromJson("{\"schemaVersion\":1,\"playerId\":\"usr-42\",\"displayName\":\"Tiger\",\"bestRackRushScore\":24,\"totalRuns\":3}");
            Require(migrated, "v1 profile migration must succeed");
            var profile = store.GetProfile();
            Require(profile.schemaVersion == LocalSandboxPersistenceStore.CurrentSchemaVersion &&
                    profile.bestRackRushScore == 24 && profile.totalRuns == 3,
                "migrated profile keeps best score and run count");

            // 2. Test build MUST be blocked from writing to Production leaderboard
            var blocked = store.SubmitRun(new RunRecordSubmission
            {
                schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion,
                runId = 1001,
                modeId = "rack_rush_classic",
                totalScore = 30,
                isTestBuild = true,
                targetEnvironment = LeaderboardEnvironment.Production,
                idempotencyKey = "run-1001"
            });
            Require(blocked.state == SubmissionSyncState.BlockedTestBuild,
                $"test build write to Production must be blocked, got {blocked.state}");

            // 3. Sandbox submission succeeds, duplicate runId is ignored
            var ok = store.SubmitRun(new RunRecordSubmission
            {
                schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion,
                runId = 1002,
                modeId = "rack_rush_classic",
                totalScore = 28,
                isTestBuild = true,
                targetEnvironment = LeaderboardEnvironment.Sandbox,
                idempotencyKey = "run-1002"
            });
            Require(ok.state == SubmissionSyncState.Synced && store.GetProfile().bestRackRushScore == 28,
                "sandbox submission syncs and updates personal best");

            var dup = store.SubmitRun(new RunRecordSubmission
            {
                schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion,
                runId = 1002,
                modeId = "rack_rush_classic",
                totalScore = 28,
                isTestBuild = true,
                targetEnvironment = LeaderboardEnvironment.Sandbox,
                idempotencyKey = "run-1002"
            });
            Require(dup.state == SubmissionSyncState.DuplicateIgnored,
                $"duplicate runId must be ignored, got {dup.state}");

            // 4. Offline queueing & retry recovery
            store.SimulateOffline = true;
            var queued = store.SubmitRun(new RunRecordSubmission
            {
                schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion,
                runId = 1003,
                modeId = "rack_rush_classic",
                totalScore = 32,
                isTestBuild = true,
                targetEnvironment = LeaderboardEnvironment.Sandbox,
                idempotencyKey = "run-1003"
            });
            Require(queued.state == SubmissionSyncState.OfflineQueued && queued.pendingCount == 1,
                "offline submission queues cleanly");

            store = new LocalSandboxPersistenceStore(LeaderboardEnvironment.Sandbox, isTestBuild: true, savePath: file);
            Require(store.GetProfile().totalRuns == 5 && store.GetProfile().pendingRetryCount == 1,
                "a relaunch preserves local runs and the pending outbox");
            var duplicateOffline = store.SubmitRun(new RunRecordSubmission { runId = 1003, idempotencyKey = "run-1003" });
            Require(duplicateOffline.state == SubmissionSyncState.DuplicateIgnored && store.GetProfile().totalRuns == 5,
                "offline duplicate after restart cannot increment the local count");
            var flushed = store.RetryPending();
            Require(flushed.state == SubmissionSyncState.Synced && flushed.pendingCount == 0 && store.GetProfile().bestRackRushScore == 32,
                "retry pending flushes queued run on reconnect");
        }

        private static void Require(bool predicate, string name)
        {
            if (!predicate) throw new InvalidOperationException("[AiBA][G4] " + name);
        }
    }
}
