using System;
using System.Runtime.InteropServices;
using System.IO;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Platform
{
    public sealed class IosMotionInput : MonoBehaviour
    {
        private const int JointCount = 9;
        private const int PreviewWidth = 144;
        private const int PreviewHeight = 192;
        private const double MaximumPoseAge = 0.25;
        private const double ReadyHoldDuration = 0.12;
        private const double MaximumChargeDuration = 2.6;
        private const float MinimumConfidence = 0.32f;

        private readonly float[] sample = new float[(JointCount + 2) * 3 + 1];
        private readonly byte[] previewBytes = new byte[PreviewWidth * PreviewHeight * 4];
        private Texture2D previewTexture;
        private RackRushCommandAdapter commands;
        private TrainingGymRackRushDriver driver;
        private VisionGuideController guide;
        private VisionSessionState state;
        private int lastFrame;
        private double selectedAt, lastPoseAt, pocketAt, chargedAt, releaseUntil;
        private long chargeSequence, runId;
        private bool requested, suspended;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void AibaPoseStart();
        [DllImport("__Internal")] private static extern void AibaPoseStop();
        [DllImport("__Internal")] private static extern void AibaPoseOpenSettings();
        [DllImport("__Internal")]
        private static extern unsafe int AibaPosePoll(ref int frame, float* sample, int length,
            byte* preview, int byteCount, out int previewAvailable);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ConnectTrainingGym()
        {
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            var controller = driver.gameObject.AddComponent<IosMotionInput>();
            controller.commands = driver.GetComponent<RackRushCommandAdapter>();
            controller.driver = driver;
            controller.guide = FindFirstObjectByType<VisionGuideController>() ?? driver.gameObject.AddComponent<VisionGuideController>();
            controller.guide.MotionRequested += controller.RequestMotion;
            controller.guide.TouchRequested += controller.RequestTouch;
            controller.guide.CameraSettingsRequested += controller.OpenCameraSettings;
            controller.commands.CapturesTouch = controller.guide.ContainsTouch;
            controller.commands.CommandEmitted += controller.RecordFallbackRelease;
        }

        private unsafe void Update()
        {
            if (!requested || suspended) return;
            var now = Time.realtimeSinceStartupAsDouble;
            int previousFrame = lastFrame;
            int status, previewAvailable;
            fixed (float* landmarks = sample)
            fixed (byte* preview = previewBytes)
                status = AibaPosePoll(ref lastFrame, landmarks, sample.Length, preview, previewBytes.Length, out previewAvailable);

            if (previewAvailable != 0)
            {
                if (previewTexture == null)
                {
                    previewTexture = new Texture2D(PreviewWidth, PreviewHeight, TextureFormat.RGBA32, false);
                    guide.SetPreview(previewTexture);
                }
                if (!guide.Model.IsPanelCollapsed)
                {
                    previewTexture.LoadRawTextureData(previewBytes);
                    previewTexture.Apply(false);
                }
            }
            if (status == 3 || status == 4)
            {
                StopTracking(status == 3 ? VisionSessionState.PermissionDenied : VisionSessionState.TouchFallback);
                requested = false;
                AibaPoseStop();
                return;
            }

            bool freshFrame = status == 2 && lastFrame != 0 && lastFrame != previousFrame;
            if (ProcessHandFrame(now, freshFrame, status == 2 || now - selectedAt > 4) && previewAvailable != 0)
                guide.CaptureReplayPreview(previewBytes, PreviewWidth, PreviewHeight, now);
        }

        private void OpenCameraSettings()
        {
            requested = true;
            RecordMotionEvent("Opened camera settings");
            AibaPoseOpenSettings();
        }

        private void RequestMotion()
        {
            if (requested && !suspended) return;
            requested = true;
            BeginTracking();
        }

        private void RequestTouch()
        {
            requested = false;
            StopTracking(VisionSessionState.TouchFallback);
            AibaPoseStop();
        }

        private void BeginTracking()
        {
            lastFrame = 0;
            selectedAt = Time.realtimeSinceStartupAsDouble;
            lastPoseAt = selectedAt;
            Publish(VisionSessionState.Initializing);
            AibaPoseStart();
        }

        private void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (!requested) return;
            if (paused)
            {
                StopTracking(VisionSessionState.Initializing);
                AibaPoseStop();
            }
            else BeginTracking();
        }

        private void OnDisable()
        {
            if (commands == null) return;
            if (requested) AibaPoseStop();
            requested = false;
            StopTracking(VisionSessionState.Off);
        }

        private void OnDestroy()
        {
            if (previewTexture != null) Destroy(previewTexture);
            if (guide == null) return;
            guide.MotionRequested -= RequestMotion;
            guide.TouchRequested -= RequestTouch;
            guide.CameraSettingsRequested -= OpenCameraSettings;
            if (commands != null)
            {
                commands.CapturesTouch = null;
                commands.CommandEmitted -= RecordFallbackRelease;
            }
        }

        private void RecordFallbackRelease(RackRushCommand command)
        {
            if (state == VisionSessionState.TouchFallback && command.kind == RackRushInput.Release)
                RecordMotionEvent("Touch release after fallback");
        }
#endif

        private bool ProcessHandFrame(double now, bool freshFrame, bool canReportTrackingLost)
        {
            if (!commands.IsSessionActive || commands.IsSessionPaused || commands.CurrentRunId != runId)
            {
                CancelCharge();
                if (runId != commands.CurrentRunId) releaseUntil = 0;
                runId = commands.CurrentRunId;
            }

            bool timedOut = now - lastPoseAt > MaximumPoseAge;
            if (timedOut)
            {
                if (OwnsCharge()) RecordMotionEvent("Tracking timeout canceled active charge");
                CancelCharge();
                driver?.LastShotController?.ApplyOffBallSample(new LastShotOffBallSample(0, false, false, false), now);
            }

            if (freshFrame)
            {
                float captureAge = sample[sample.Length - 1];
                var first = PreviewWrist(JointCount);
                var second = PreviewWrist(JointCount + 1);
                if (captureAge >= 0 && captureAge <= MaximumPoseAge)
                {
                    guide.SetHands(first, second);
                    SendOffBallSample(now, first, second);
                    if (first.HasValue || second.HasValue)
                    {
                        lastPoseAt = now;
                        ReadGesture(now, first, second);
                        return true;
                    }
                }
                else SendOffBallSample(now, null, null);
                pocketAt = 0;
            }

            if (timedOut && canReportTrackingLost)
            {
                guide.SetHands(null, null);
                Publish(VisionSessionState.TrackingLost);
            }
            return false;
        }

        private void SendOffBallSample(double now, Vector2? first, Vector2? second)
        {
            if (driver?.LastShotController == null) return;
            bool shouldersValid = Confidence(1) >= MinimumConfidence && Confidence(2) >= MinimumConfidence;
            bool wristsValid = first.HasValue && second.HasValue;
            if (!shouldersValid)
            {
                driver.LastShotController.ApplyOffBallSample(new LastShotOffBallSample(0, false, false, false), now);
                return;
            }

            double shoulderCenterX = (1.0 - X(1) + 1.0 - X(2)) * 0.5;
            double shoulderCenterY = (Y(1) + Y(2)) * 0.5;
            double shoulderWidth = Math.Abs(X(1) - X(2));
            bool handsRaised = wristsValid && Y(JointCount) > shoulderCenterY + Math.Max(0.035, shoulderWidth * 0.28) &&
                Y(JointCount + 1) > shoulderCenterY + Math.Max(0.035, shoulderWidth * 0.28);
            driver.LastShotController.ApplyOffBallSample(
                new LastShotOffBallSample(shoulderCenterX, handsRaised, wristsValid), now);
        }

        private void ReadGesture(double now, Vector2? first, Vector2? second)
        {
            var motion = now < releaseUntil ? VisionMotionPhase.Release : VisionMotionPhase.Ready;
            if (chargeSequence != 0)
            {
                if (!OwnsCharge() || now - chargedAt > MaximumChargeDuration)
                {
                    CancelCharge();
                }
                else if (HandShotZones.InRelease(first) || HandShotZones.InRelease(second))
                {
                    commands.RequestRelease();
                    commands.CurrentRunUsedMotion = true;
                    chargeSequence = 0;
                    releaseUntil = now + 0.4;
                    motion = VisionMotionPhase.Release;
                    float captureAge = sample[sample.Length - 1];
                    RecordMotionEvent(captureAge < 0 ? "Motion release accepted" :
                        $"Motion release accepted. Camera frame age {captureAge * 1000:F0} ms");
                }
                else motion = VisionMotionPhase.Charging;
            }
            else if (commands.IsSessionActive && !commands.IsSessionPaused && now >= releaseUntil)
            {
                bool inPocket = HandShotZones.InCharge(first) && HandShotZones.InCharge(second);
                if (!inPocket) pocketAt = 0;
                else if (pocketAt == 0) pocketAt = now;
                else if (now - pocketAt >= ReadyHoldDuration && !commands.IsHoldingCharge)
                {
                    var command = commands.RequestBeginCharge();
                    if (command.sequence != 0 && commands.IsHoldingCharge)
                    {
                        chargeSequence = command.sequence;
                        chargedAt = now;
                        motion = VisionMotionPhase.Charging;
                    }
                    pocketAt = 0;
                }
            }

            Publish(VisionSessionState.TrackingActive, motion,
                Mathf.Max(Confidence(JointCount), Confidence(JointCount + 1)));
        }

        private float X(int index) => sample[index * 3];
        private float Y(int index) => sample[index * 3 + 1];
        private float Confidence(int index) => sample[index * 3 + 2];
        private Vector2? PreviewWrist(int index) => Confidence(index) >= MinimumConfidence
            ? (Vector2?)new Vector2(1f - X(index), Y(index)) : null;

        private bool OwnsCharge() => chargeSequence != 0 && commands.IsHoldingCharge &&
            commands.CurrentRunId == runId && commands.LastCommandSequence == chargeSequence;

        private void CancelCharge()
        {
            if (OwnsCharge()) commands.RequestCancelCharge();
            chargeSequence = 0;
            pocketAt = 0;
        }

        private void StopTracking(VisionSessionState nextState)
        {
            CancelCharge();
            driver?.LastShotController?.ApplyOffBallSample(
                new LastShotOffBallSample(0, false, false, false), Time.realtimeSinceStartupAsDouble);
            releaseUntil = 0;
            guide.SetHands(null, null);
            guide.SetPreview(null);
            if (previewTexture != null)
            {
                Destroy(previewTexture);
                previewTexture = null;
            }
            Publish(nextState);
        }

        private Vector2[] ReadSkeleton()
        {
            for (int i = 1; i < JointCount; i++)
                if (Confidence(i) < MinimumConfidence) return Array.Empty<Vector2>();
            Vector2 Point(int index) => new Vector2(1f - X(index), 1f - Y(index));
            var chest = (Point(1) + Point(2)) * 0.5f;
            var hips = (Point(7) + Point(8)) * 0.5f;
            return new[] { chest, Point(2), Point(4), Point(6), Point(1), Point(3), Point(5),
                Vector2.Lerp(chest, hips, 0.5f), hips };
        }

        private static void RecordMotionEvent(string message)
        {
            Debug.Log($"[AiBA][NAT-01] {message}");
#if UNITY_IOS && !UNITY_EDITOR
            if (Application.identifier != "com.aiba.basketball.dev") return;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "motion-acceptance.log");
                string line = $"{DateTime.UtcNow:O} {Application.version} {message}\n";
                if (File.Exists(path) && new FileInfo(path).Length >= 32 * 1024)
                    File.WriteAllText(path, line);
                else
                    File.AppendAllText(path, line);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[AiBA][NAT-01] Acceptance log unavailable: {error.GetType().Name}");
            }
#endif
        }

        private void Publish(VisionSessionState nextState, VisionMotionPhase motion = VisionMotionPhase.Ready,
            float confidence = 0f, float progress = 0f)
        {
            if (state != nextState) RecordMotionEvent(nextState.ToString());
            state = nextState;
            guide.ApplyNativeSample(new VisionTelemetrySample
            {
                state = nextState,
                motionPhase = motion,
                trackingConfidence01 = confidence,
                calibrationProgress01 = progress,
                skeletonPoints = nextState == VisionSessionState.TrackingActive ? ReadSkeleton() : null,
                timestampSeconds = Time.realtimeSinceStartupAsDouble
            });
        }
    }
}
