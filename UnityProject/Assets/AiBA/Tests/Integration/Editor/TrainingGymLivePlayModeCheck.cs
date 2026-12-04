using System;
using System.IO;
using System.Reflection;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    [InitializeOnLoad]
    public static class TrainingGymLivePlayModeCheck
    {
        private const string Armed = "AiBA.TrainingGymLiveCheck.Armed";
        private const string CheckVideo = "AiBA.TrainingGymLiveCheck.CheckVideo";
        private const string CheckAssistant = "AiBA.TrainingGymLiveCheck.CheckAssistant";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private static bool started;
        private static double deadline;

        static TrainingGymLivePlayModeCheck()
        {
            if (SessionState.GetBool(Armed, false)) Watch();
        }

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            Require(presenter != null, "TrainingGym presenter");
            var driver = presenter.gameObject.AddComponent<TrainingGymRackRushDriver>();
            var binding = new SerializedObject(driver);
            binding.FindProperty("heldBallVisual").objectReferenceValue =
                new SerializedObject(presenter).FindProperty("heldBallVisual").objectReferenceValue;
            binding.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EnterPlayMode();
        }

        public static void RunWiredScene() => RunSavedScene(false);

        public static void RunG3WiredScene() => RunSavedScene(true);

        public static void RunReplayResultScene() => RunSavedScene(true, checkVideo: true);

        private static void RunSavedScene(bool checkAssistant, bool checkVideo = false)
        {
            EditorSceneManager.OpenScene(ScenePath);
            var drivers = UnityEngine.Object.FindObjectsByType<TrainingGymRackRushDriver>(FindObjectsSortMode.None);
            Require(drivers.Length == 1 && drivers[0].enabled && drivers[0].gameObject.activeInHierarchy,
                "The saved TrainingGym scene needs exactly one enabled TrainingGymRackRushDriver.");
            var driver = drivers[0];
            var presenter = driver.GetComponent<RackRushScenePresenter>();
            Require(driver.GetComponent<RackRushCommandAdapter>() != null &&
                presenter != null && presenter.FlightBallTransform != null,
                "Attach the production command adapter and a presenter with a flight ball.");
            var heldBall = new SerializedObject(driver).FindProperty("heldBallVisual").objectReferenceValue;
            var presentedHeldBall = new SerializedObject(presenter).FindProperty("heldBallVisual").objectReferenceValue;
            Require(heldBall != null && heldBall == presentedHeldBall,
                "Bind the live driver and presenter to the same held ball in the saved scene.");
            if (checkAssistant)
            {
                Require(UnityEngine.Object.FindObjectsByType<RackRushAssistantVisual>(FindObjectsSortMode.None).Length == 1,
                    "G3 TrainingGym needs one saved assistant");
                Require(UnityEngine.Object.FindObjectsByType<TrainingGymShooterAnimator>(FindObjectsSortMode.None).Length == 1,
                    "G3 TrainingGym needs the saved shooter animator");
            }
            SessionState.SetBool(CheckAssistant, checkAssistant);
            SessionState.SetBool(CheckVideo, checkVideo);
            EnterPlayMode();
        }

        private static void EnterPlayMode()
        {
            SessionState.SetBool(Armed, true);
            Watch();
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            deadline = EditorApplication.timeSinceStartup + 45;
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
        }

        private static void Check()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "TrainingGym Play Mode timed out");
                if (!EditorApplication.isPlaying) return;

                var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                Require(driver != null, "live driver in TrainingGym");
                if (!started)
                {
                    AudioListener.volume = 0;
                    PersistenceLeaderboardBridge.RegisterService(() => new LocalSandboxPersistenceStore());
                    driver.StartInteractiveRun();
                    Require(!driver.IsInMenu && driver.Session.Current.runId == 1, "starting from the live entry must open run 1");
                    var replayer = driver.GetComponent<RackRushSampleReplayer>();
                    var sampleDriver = driver.GetComponent<RackRushSampleSessionDriver>();
                    Require((replayer == null || !replayer.enabled) && (sampleDriver == null || !sampleDriver.enabled),
                        "exactly one active rules loop");
                    started = true;
                    return;
                }

                if (driver.Session.Current.tick < 2) return;
                Time.timeScale = 0;
                VerifyRound(driver);
                var g3 = SessionState.GetBool(CheckAssistant, false);
                Finish(true, g3
                    ? "live TrainingGym start, shooter motion, assistant refill, pause, overlap, result and retry"
                    : "live TrainingGym start, shot, pause, concurrent ball visibility, result and retry");
            }
            catch (Exception error)
            {
                Finish(false, error.ToString());
            }
        }

        private static void VerifyRound(TrainingGymRackRushDriver driver)
        {
            var session = driver.Session;
            var commands = driver.GetComponent<RackRushCommandAdapter>();
            var presenter = driver.GetComponent<RackRushScenePresenter>();
            var held = (GameObject)new SerializedObject(driver).FindProperty("heldBallVisual").objectReferenceValue;
            Require(held != null && held.activeSelf && session.RackStock == 4, "initial held ball and rack stock");
            var animator = SessionState.GetBool(CheckAssistant, false)
                ? UnityEngine.Object.FindFirstObjectByType<TrainingGymShooterAnimator>()
                : null;
            void Step(int ticks)
            {
                driver.Advance(ticks / 60.0);
                if (animator != null) animator.UpdatePose(ticks / 60f);
            }

            var motion = animator != null ? animator.GetComponent<AvatarShotMotionController>() : null;
            void RequirePhase(AvatarShotPhase phase)
            {
                if (motion != null) Require(motion.CurrentPhase == phase, $"shooter should be in {phase}");
            }

            commands.RequestBeginCharge();
            Step(41);
            RequirePhase(AvatarShotPhase.Charge);
            commands.RequestRelease();
            Step(5);
            Require(held.activeSelf && session.ReleasePending && presenter.BallReleasedTriggerCount == 0,
                "the committed shot must remain visible in the hand until release");
            RequirePhase(AvatarShotPhase.Release);
            var handPosition = held.transform.position;
            Step(1);
            RequirePhase(AvatarShotPhase.FollowThrough);
            Require(presenter.BallReleasedTriggerCount == 1 && presenter.FlightBallTransform.gameObject.activeSelf && !held.activeSelf,
                "first shot released from the live core");
            Require(Vector3.Distance(presenter.FlightBallTransform.position, handPosition) < 0.001f,
                "the visible ball must leave the hand on the exact release tick");
            commands.RequestBeginCharge();
            Require(!commands.IsHoldingCharge, "a press before supply is ready must not latch the command adapter");

            Step(20);
            commands.HandleAppBackgrounded();
            Step(1);
            var paused = session.Current;
            Step(60);
            Require(paused.paused && session.Current.remainingTicks == paused.remainingTicks &&
                session.Current.ballPosition.Equals(paused.ballPosition), "background pause freezes the ball and the game clock");

            commands.RequestResume();
            Step(27);
            Require(held.activeSelf && presenter.FlightBallTransform.gameObject.activeSelf && session.CanShoot,
                "live scene must display the held ball and the previous flight at the same time");
            Require(Vector3.Distance(presenter.FlightBallTransform.position,
                RackRushScenePresenter.ToVector3(session.Current.ballPosition)) < 0.001f,
                "the first ball's visible position must converge to the physical trajectory");
            RequirePhase(AvatarShotPhase.Catch);
            CaptureIfRequested("Held");
            if (SessionState.GetBool(CheckAssistant, false)) VerifyAssistant(driver, commands);

            commands.RequestBeginCharge();
            Step(1);
            commands.RequestRelease();
            Step(5);
            handPosition = held.transform.position;
            Step(1);
            var extra = presenter.FlightBallTransform.parent.Find("RackRushFlight2");
            Require(extra != null && extra.gameObject.activeSelf && presenter.FlightBallTransform.gameObject.activeSelf,
                "two shots must keep distinct visible balls in flight");
            Require(Vector3.Distance(extra.position, handPosition) < 0.001f &&
                Vector3.Distance(extra.position, presenter.FlightBallTransform.position) > 0.1f,
                "the second ball must start at the hand while the first keeps its own position");

            Step(12);
            CaptureIfRequested("Overlap");
            commands.RequestPause();
            var firstPaused = presenter.FlightBallTransform.position;
            var secondPaused = extra.position;
            Step(60);
            Require(Vector3.Distance(presenter.FlightBallTransform.position, firstPaused) < 0.001f &&
                Vector3.Distance(extra.position, secondPaused) < 0.001f, "pause must freeze both flying balls");
            commands.RequestResume();
            // A short shot can start and remain below rim height, reaching the terminal decision.
            Step(365);
            Require(presenter.TotalScore == 2 && session.Attempts == 2 && session.Makes == 1,
                "one made shot and one miss must score exactly two points");
            Require(presenter.ShotResolvedTriggerCount == 2 && !extra.gameObject.activeSelf,
                "each shot must settle once and the extra flight visual must be recycled");

            Step(1800);
            Require(driver.IsResultVisible && session.LevelResults.Count == 1 && !session.LevelResults[0].Passed,
                "timeout must show the real round result");
            var localProfile = PersistenceLeaderboardBridge.Current.GetProfile();
            Require(localProfile.totalRuns == 1 && localProfile.bestRackRushScore == session.Current.totalScore,
                "the live core must save a finished round without a result menu repaint");
            if (SessionState.GetBool(CheckVideo, false)) VerifyVideoResult(presenter);
            driver.RetryInteractiveRun();
            Require(!driver.IsResultVisible && session.Current.runId == 2 && session.Current.remainingTicks == 1800 &&
                session.Attempts == 0 && session.Makes == 0 && session.RackStock == 4, "retry must open a clean run");
            if (animator != null)
            {
                for (var shot = 0; shot < 2; shot++)
                {
                    Require(session.CanShoot, "rapid refill setup must have the next held ball");
                    commands.RequestBeginCharge();
                    Step(1);
                    commands.RequestRelease();
                    Step(49);
                }
                VerifyAssistantRail(driver);
            }
            driver.QuitToMenu();
            Require(driver.IsInMenu && !session.AcceptsInput && !held.activeSelf &&
                !presenter.FlightBallTransform.gameObject.activeSelf, "leaving must stop gameplay and clear visual objects");
            if (SessionState.GetBool(CheckVideo, false))
            {
                VerifyReplayAvailability(driver, commands);
                VerifyMotionRecovery(driver, commands);
            }
        }

        private static void VerifyReplayAvailability(TrainingGymRackRushDriver driver, RackRushCommandAdapter commands)
        {
            var replay = UnityEngine.Object.FindFirstObjectByType<TrainingGymLiveReplayBridge>();
            var guide = UnityEngine.Object.FindFirstObjectByType<VisionGuideController>();
            TrainingGymLiveReplayBridge.RegisterExportSink(() => new ResultVideoProbe());
            try
            {
                driver.StartInteractiveRun();
                driver.Advance(31);
                Require(driver.IsResultVisible && driver.Session.Attempts == 0 &&
                    !replay.ShowReplayAction && !replay.CanToggleCameraPip &&
                    replay.ReplayAvailabilityNote.Contains("No shot recorded"),
                    "a timed-out run with no releases must explain the missing replay without an export action");

                driver.RetryInteractiveRun();
                guide.ApplyNativeSample(new VisionTelemetrySample { state = VisionSessionState.TrackingActive });
                var preview = new byte[144 * 192 * 4];
                guide.CaptureReplayPreview(preview, 144, 192, Time.realtimeSinceStartupAsDouble);
                commands.RequestBeginCharge();
                driver.Advance(1d / 60);
                commands.RequestRelease();
                driver.Advance(36);
                Require(driver.IsResultVisible && driver.Session.Attempts == 1 && driver.Session.Makes == 0 &&
                    replay.ShowReplayAction && replay.CanToggleCameraPip && !replay.IncludeCameraPip,
                    "a single miss must create a replay with optional captured camera, off by default");
                replay.ToggleCameraPip();
                Require(replay.IncludeCameraPip, "the result page must allow explicitly adding recorded footage");
                Debug.Log("[AiBA][NAT-02] PASS no-release guidance, single-miss highlight, optional camera");
            }
            finally
            {
                guide.ApplyNativeSample(new VisionTelemetrySample { state = VisionSessionState.Off });
                TrainingGymLiveReplayBridge.RegisterExportSink(null);
                driver.QuitToMenu();
            }
        }

        private static void VerifyMotionRecovery(TrainingGymRackRushDriver driver, RackRushCommandAdapter commands)
        {
            var type = Type.GetType("AiBA.Platform.IosMotionInput, AiBA.Platform", throwOnError: true);
            var input = driver.gameObject.AddComponent(type);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var guide = UnityEngine.Object.FindFirstObjectByType<VisionGuideController>();
            type.GetField("commands", flags).SetValue(input, commands);
            type.GetField("guide", flags).SetValue(input, guide);
            var sample = (float[])type.GetField("sample", flags).GetValue(input);
            var process = type.GetMethod("ProcessHandFrame", flags);
            void Frame(double now, float? first = null, float? second = null, float age = 0.06f)
            {
                int left = sample.Length - 7, right = sample.Length - 4;
                sample[left] = 0.35f;
                sample[left + 1] = first.GetValueOrDefault();
                sample[left + 2] = first.HasValue ? 1 : 0;
                sample[right] = 0.65f;
                sample[right + 1] = second.GetValueOrDefault();
                sample[right + 2] = second.HasValue ? 1 : 0;
                sample[sample.Length - 1] = age;
                process.Invoke(input, new object[] { now, true, true });
            }

            try
            {
                driver.StartInteractiveRun();
                Frame(1, .85f, .85f);
                Frame(1.13, .85f, .85f);
                Require(commands.IsHoldingCharge, "two fresh hands below the line must charge the live ball");
                Frame(1.16);
                Frame(1.4, .2f, age: .31f);
                Require(!commands.IsHoldingCharge && driver.Session.Attempts == 0 &&
                    guide.Model.State == VisionSessionState.TrackingLost,
                    "tracking loss and a late high hand must cancel without releasing");
                Frame(1.46, .2f);
                Require(guide.Model.State == VisionSessionState.TrackingActive && !commands.IsHoldingCharge &&
                    driver.Session.Attempts == 0, "a high hand returning on its own must not fire a shot");
                Frame(1.55, .85f, .85f);
                Frame(1.7, .85f, .85f);
                Require(commands.IsHoldingCharge, "both hands can start a new charge after recovery");
                Frame(1.74, .2f);
                driver.Advance(.2);
                Require(!commands.IsHoldingCharge && driver.Session.Attempts == 1 && commands.CurrentRunUsedMotion,
                    "a new valid two-hand gesture must commit exactly one live shot after recovery");
                Debug.Log("[AiBA][NAT-01] PASS live charge cancellation, stale frame rejection and recovered motion release");
            }
            finally
            {
                driver.QuitToMenu();
                guide.ApplyNativeSample(new VisionTelemetrySample { state = VisionSessionState.Off });
                UnityEngine.Object.DestroyImmediate(input);
            }
        }

        private static void VerifyVideoResult(RackRushScenePresenter presenter)
        {
            var replay = UnityEngine.Object.FindFirstObjectByType<TrainingGymLiveReplayBridge>();
            Require(replay != null && replay.Buffer.Frames.Count > 0, "the saved scene must record the live run");
            var sink = new ResultVideoProbe();
            TrainingGymLiveReplayBridge.RegisterExportSink(() => sink);
            try
            {
                Require(replay.ShowReplayAction && replay.ReplayActionLabel == "Export Video",
                    "the live result page must expose the video action before the encoder is created");
                Require(!replay.CanToggleCameraPip && replay.ReplayAvailabilityNote.Contains("No camera in this clip"),
                    "a touch shot can export and explains the absence of camera footage");
                void PressReplayAction() => replay.ReplayAction(Camera.main, presenter.FlightBallTransform);
                void AdvanceExport() => replay.SendMessage("Update");

                PressReplayAction();
                AdvanceExport();
                Require(sink.WriteAttempts == 1 && sink.EncodedFrames == 0 && replay.ReplayActionLabel == "Cancel Export",
                    "a temporarily busy writer must leave the export running");
                AdvanceExport();
                Require(sink.EncodedFrames == 1 && sink.WriteAttempts == 2,
                    "the writer must receive the same RGBA frame after becoming ready");

                PressReplayAction();
                Require(!sink.Active && replay.ReplayActionLabel == "Export Video",
                    "Cancel Export must release the writer and offer another export");

                PressReplayAction();
                AdvanceExport();
                replay.SendMessage("OnApplicationPause", true);
                replay.SendMessage("OnApplicationPause", false);
                Require(!sink.Active && replay.ReplayActionLabel == "Export Video",
                    "backgrounding during export must release the writer and permit a foreground retry");

                sink.FailNextFrame = true;
                PressReplayAction();
                AdvanceExport();
                AdvanceExport();
                Require(!sink.Active && replay.LastExportStatus == sink.LastWriteError &&
                    replay.ReplayActionLabel == "Export Video", "a write failure must show the encoder error and permit a retry");

                PressReplayAction();
                for (int step = 0; step < 150 && replay.ReplayActionLabel == "Cancel Export"; step++) AdvanceExport();
                Require(replay.ReplayActionLabel == "Share Video" && sink.EncodedFrames > 0 && !sink.Active,
                    "a retry must finish encoding and expose the share action");

                PressReplayAction();
                PressReplayAction();
                Require(sink.ShareRequests == 1 && sink.ShareState == 1,
                    "a pending share sheet must block duplicate requests");
                sink.ShareState = 3;
                AdvanceExport();
                Require(replay.LastExportStatus == "Share canceled." && replay.ReplayActionLabel == "Share Video",
                    "dismissing the share sheet must preserve the completed clip");
                PressReplayAction();
                Require(sink.ShareRequests == 2, "sharing must be available again after dismissal");
                sink.ShareState = 2;
                AdvanceExport();
                Require(replay.LastExportStatus == "Replay shared.", "a completed share must update the result page");
                Debug.Log("[AiBA][NAT-02] PASS live result: encoder retry, cancel, background, restart, share dismissal and reopen");
            }
            finally
            {
                replay.CancelExport();
                TrainingGymLiveReplayBridge.RegisterExportSink(null);
            }
        }

        private sealed class ResultVideoProbe : IReplayStreamingExportSink
        {
            private const string ClipPath = "mock://replay.mp4";
            public bool Active { get; private set; }
            public bool FailNextFrame { get; set; }
            public int WriteAttempts { get; private set; }
            public int EncodedFrames { get; private set; }
            public int ShareRequests { get; private set; }
            public int ShareState { get; set; }
            public string LastWriteError => "Video encoder error 5 at frame 1.";

            public bool BeginExport(ExportSessionSpec spec)
            {
                if (Active || spec.width != 432 || spec.height != 768) return false;
                Active = true;
                WriteAttempts = 0;
                EncodedFrames = 0;
                return true;
            }

            public ReplayWriteResult WriteVideoFrame(int index, Texture2D frame, bool pipWasIncluded)
            {
                WriteAttempts++;
                if (WriteAttempts == 1) return ReplayWriteResult.Busy;
                if (FailNextFrame)
                {
                    FailNextFrame = false;
                    return ReplayWriteResult.Failed;
                }
                if (!Active || index != EncodedFrames || frame == null || frame.format != TextureFormat.RGBA32 ||
                    frame.GetRawTextureData<byte>().Length != 432 * 768 * 4 || pipWasIncluded) return ReplayWriteResult.Failed;
                EncodedFrames++;
                return ReplayWriteResult.Accepted;
            }

            public ReplayWriteResult WriteAudioSamples(float[] pcm, int sampleFrames) => throw new NotSupportedException();
            public bool SubmitVideoFrame(int index, double pts, Texture2D frame, bool pip, bool skeleton) => throw new NotSupportedException();
            public bool SubmitAudioSamples(float[] pcm, int frames, double pts) => throw new NotSupportedException();
            public ExportResult EndExport() => throw new NotSupportedException();
            public bool BeginFinishing() => Active && EncodedFrames > 0;
            public bool TryGetResult(out ExportResult result)
            {
                Active = false;
                result = new ExportResult { outcome = ExportOutcome.Succeeded, outputFilePath = ClipPath };
                return true;
            }
            public void CancelExport() => Active = false;
            public bool ShareFile(string path)
            {
                if (path != ClipPath) return false;
                ShareRequests++;
                ShareState = 1;
                return true;
            }
        }

        private static void VerifyAssistant(TrainingGymRackRushDriver driver, RackRushCommandAdapter commands)
        {
            var session = driver.Session;
            var assistant = UnityEngine.Object.FindFirstObjectByType<RackRushAssistantVisual>();
            var data = new SerializedObject(assistant);
            var ball = (Transform)data.FindProperty("spareBall").objectReferenceValue;
            var slots = data.FindProperty("rackSlots");
            Require(session.TryGetRefill(out var initialRefill) && initialRefill.SlotIndex == 3,
                "the assistant should fill the fourth slot while three balls are on the rack");
            for (var i = 1; i < slots.arraySize; i++)
            {
                var previous = (Transform)slots.GetArrayElementAtIndex(i - 1).objectReferenceValue;
                var next = (Transform)slots.GetArrayElementAtIndex(i).objectReferenceValue;
                Require(Vector3.Distance(previous.position, next.position) >= TrainingGymConfig.BallRadius * 2,
                    "balls in adjacent rack slots must not overlap");
            }
            assistant.UpdatePose(0);
            var initialBallPosition = ball.position;
            var initialStock = session.RackStock;

            for (var i = 0; i < 90 && session.TryGetRefill(out var carry) && carry.Progress < 0.58f; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            Require(ball.gameObject.activeSelf && Vector3.Distance(initialBallPosition, ball.position) > 0.05f,
                "the assistant should lift one spare ball toward the rack");
            var leftWrist = FindAssistantWrist(assistant, "LeftHand");
            var rightWrist = FindAssistantWrist(assistant, "RightHand");
            var gripDistance = TrainingGymConfig.BallRadius + 0.08f;
            Require(Vector3.Distance(leftWrist.position, ball.position) < gripDistance &&
                Vector3.Distance(rightWrist.position, ball.position) < gripDistance,
                "both wrists must reach the ball during the carry");
            CaptureIfRequested("AssistantCarry", assistant.transform);

            commands.RequestPause();
            var pausedPosition = ball.position;
            driver.Advance(15.0 / 60);
            assistant.UpdatePose(0.25f);
            Require(ball.position == pausedPosition && session.RackStock == initialStock,
                "pause must freeze the assistant's ball and the rack stock");
            commands.RequestResume();

            for (var i = 0; i < 90 && session.TryGetRefill(out var refill) && refill.Progress < 0.90f; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            var slot = (Transform)slots.GetArrayElementAtIndex(initialRefill.SlotIndex).objectReferenceValue;
            Require(Vector3.Distance(ball.position, slot.position) < 0.10f,
                "the carried ball must arrive at the empty slot");
            CaptureIfRequested("AssistantPlace", assistant.transform);
            var leftGap = Vector3.Distance(leftWrist.position, ball.position);
            var rightGap = Vector3.Distance(rightWrist.position, ball.position);
            Require(leftGap < gripDistance && rightGap < gripDistance,
                $"assistant place gaps: left {leftGap:F3}, right {rightGap:F3}, ball {ball.position}, left {leftWrist.position}, right {rightWrist.position}");

            for (var i = 0; i < 15 && session.RackStock == initialStock; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            Require(session.RackStock == initialStock + 1 && !ball.gameObject.activeSelf,
                "only the placed ball may enter rack stock, and the carried visual must clear");
        }

        private static void VerifyAssistantRail(TrainingGymRackRushDriver driver)
        {
            var session = driver.Session;
            Require(session.TryGetRefill(out var refill) && refill.SlotIndex == 2,
                "rapid successive shots must leave a deeper empty slot to fill");
            var assistant = UnityEngine.Object.FindFirstObjectByType<RackRushAssistantVisual>();
            var data = new SerializedObject(assistant);
            var ball = (Transform)data.FindProperty("spareBall").objectReferenceValue;
            var slots = data.FindProperty("rackSlots");
            var railEntry = (Transform)slots.GetArrayElementAtIndex(3).objectReferenceValue;
            var target = (Transform)slots.GetArrayElementAtIndex(2).objectReferenceValue;
            for (var i = 0; i < 74 && session.TryGetRefill(out refill) && refill.Progress < 0.80f; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            Require(ball.gameObject.activeSelf && Vector3.Distance(ball.position, railEntry.position) < 0.04f,
                "the assistant must put the ball at the accessible end of the rail");
            for (var i = 0; i < 15 && session.TryGetRefill(out refill) && refill.Progress < 0.96f; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            Require(ball.gameObject.activeSelf && Vector3.Distance(ball.position, target.position) < 0.04f,
                "the ball must travel through empty rail space to the deeper slot");
            for (var i = 0; i < 10 && session.RackStock == 2; i++)
                driver.Advance(1.0 / 60);
            assistant.UpdatePose(0);
            Require(session.RackStock == 3 && !ball.gameObject.activeSelf,
                "the deeper handoff must add exactly one ball before the next refill");
        }

        private static Transform FindAssistantWrist(RackRushAssistantVisual assistant, string suffix)
        {
            foreach (var bone in assistant.GetComponentsInChildren<Transform>())
                if (bone.name.EndsWith(suffix, StringComparison.Ordinal)) return bone;
            throw new InvalidOperationException($"assistant wrist {suffix} missing");
        }

        private static void CaptureIfRequested(string stage, Transform focus = null)
        {
            var output = Environment.GetEnvironmentVariable("AIBA_TRAINING_GYM_CAPTURE");
            if (string.IsNullOrEmpty(output)) return;
            Directory.CreateDirectory(output);
            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            var camera = Camera.main;
            var initialPreset = rig.ActivePreset;
            var initialTarget = camera.targetTexture;
            var initialActive = RenderTexture.active;
            var render = new RenderTexture(1152, 704, 24);
            var pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
            var skinned = focus != null ? focus.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            var initialSkinning = skinned != null && skinned.forceMatrixRecalculationPerRender;
            try
            {
                if (skinned != null) skinned.forceMatrixRecalculationPerRender = true;
                camera.targetTexture = render;
                foreach (var preset in new[] { GymCameraPreset.Match, GymCameraPreset.Front, GymCameraPreset.SideClear })
                {
                    rig.SetCameraPreset(preset);
                    camera.Render();
                    RenderTexture.active = render;
                    pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, $"{stage}-{preset}.png"), pixels.EncodeToPNG());
                }
                if (focus != null)
                {
                    var target = focus.position + focus.up * 1.1f + focus.forward * 0.24f;
                    camera.transform.position = target + focus.forward * 0.75f - focus.right * 1.35f + focus.up * 0.7f;
                    camera.transform.LookAt(target);
                    camera.Render();
                    RenderTexture.active = render;
                    pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, $"{stage}-Detail.png"), pixels.EncodeToPNG());
                }
            }
            finally
            {
                if (skinned != null) skinned.forceMatrixRecalculationPerRender = initialSkinning;
                camera.targetTexture = initialTarget;
                RenderTexture.active = initialActive;
                rig.SetCameraPreset(initialPreset);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(bool passed, string result)
        {
            EditorApplication.update -= Check;
            var label = SessionState.GetBool(CheckAssistant, false) ? "[AiBA][QA-01]" : "[AiBA][INT-01]";
            SessionState.EraseBool(Armed);
            SessionState.EraseBool(CheckAssistant);
            SessionState.EraseBool(CheckVideo);
            if (passed) Debug.Log(label + " PASS " + result);
            else Debug.LogError(label + " " + result);
            EditorApplication.Exit(passed ? 0 : 1);
        }
    }
}
