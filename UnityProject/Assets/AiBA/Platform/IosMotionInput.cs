using System;
using System.Runtime.InteropServices;
using AiBA.Bootstrap;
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
        private const double CalibrationDuration = 0.35;
        private const double ReadyHoldDuration = 0.12;
        private const double MaximumChargeDuration = 2.6;
        private const float MinimumConfidence = 0.32f;

        private readonly float[] sample = new float[JointCount * 3 + 1];
        private readonly byte[] previewBytes = new byte[PreviewWidth * PreviewHeight * 4];
        private Texture2D previewTexture;
        private RackRushCommandAdapter commands;
        private VisionGuideController guide;
        private VisionSessionState state;
        private int lastFrame;
        private double selectedAt, lastPoseAt, calibrationAt, pocketAt, chargedAt, releaseUntil;
        private long chargeSequence, runId;
        private int chargingWrist = -1;
        private bool requested, suspended, calibrated;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void AibaPoseStart();
        [DllImport("__Internal")] private static extern void AibaPoseStop();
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
            controller.guide = FindFirstObjectByType<VisionGuideController>() ?? driver.gameObject.AddComponent<VisionGuideController>();
            controller.guide.MotionRequested += controller.RequestMotion;
            controller.guide.TouchRequested += controller.RequestTouch;
            controller.commands.CapturesTouch = controller.guide.ContainsTouch;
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

            if (!commands.IsSessionActive || commands.IsSessionPaused || commands.CurrentRunId != runId)
            {
                CancelCharge();
                if (runId != commands.CurrentRunId) releaseUntil = 0;
                runId = commands.CurrentRunId;
            }

            bool timedOut = now - lastPoseAt > MaximumPoseAge;
            if (timedOut)
            {
                CancelCharge();
                calibrated = false;
                calibrationAt = 0;
            }

            if (status == 2 && lastFrame != 0 && lastFrame != previousFrame)
            {
                float captureAge = sample[sample.Length - 1];
                if (captureAge <= MaximumPoseAge && TryReadPose(out int wrist, out float shoulderY, out float hipY))
                {
                    lastPoseAt = now;
                    ReadGesture(now, wrist, shoulderY, hipY);
                    return;
                }
            }

            if (timedOut && (status == 2 || now - selectedAt > 4))
            {
                guide.ClearPoseGuide();
                Publish(VisionSessionState.TrackingLost);
            }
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
            if (commands != null) commands.CapturesTouch = null;
        }
#endif

        private bool TryReadPose(out int wrist, out float shoulderY, out float hipY)
        {
            wrist = Confidence(5) >= Confidence(6) ? 5 : 6;
            shoulderY = (Y(1) + Y(2)) * 0.5f;
            hipY = (Y(7) + Y(8)) * 0.5f;
            if (Confidence(7) < MinimumConfidence || Confidence(8) < MinimumConfidence)
                hipY = shoulderY + Mathf.Clamp((shoulderY - Y(0)) * 1.75f, 0.14f, 0.45f);
            return Confidence(0) >= MinimumConfidence &&
                Confidence(1) >= MinimumConfidence && Confidence(2) >= MinimumConfidence &&
                (Confidence(5) >= MinimumConfidence || Confidence(6) >= MinimumConfidence) &&
                Mathf.Abs(X(1) - X(2)) >= 0.08f && shoulderY - Y(0) >= 0.04f && hipY - shoulderY >= 0.10f;
        }

        private void ReadGesture(double now, int wrist, float shoulderY, float hipY)
        {
            float pocketTop = Mathf.Lerp(shoulderY, hipY, 0.72f);
            float center = (X(1) + X(2)) * 0.5f;
            float pocketWidth = Mathf.Max(0.17f, Mathf.Abs(X(1) - X(2)));
            float releaseLine = Mathf.Lerp(Y(0), shoulderY, 0.6f);
            float left = Mathf.Clamp01(1f - center - pocketWidth);
            float right = Mathf.Clamp01(1f - center + pocketWidth);
            guide.SetPoseGuide(Rect.MinMaxRect(left, Mathf.Clamp01(pocketTop), right, 1f), releaseLine,
                PreviewWrist(5), PreviewWrist(6));

            if (!calibrated)
            {
                if (calibrationAt == 0) calibrationAt = now;
                var progress = (float)((now - calibrationAt) / CalibrationDuration);
                calibrated = progress >= 1f;
                if (!calibrated)
                {
                    Publish(VisionSessionState.Calibrating, progress: progress);
                    return;
                }
            }

            var motion = now < releaseUntil ? VisionMotionPhase.Release : VisionMotionPhase.Ready;
            if (chargeSequence != 0)
            {
                if (!OwnsCharge() || Confidence(chargingWrist) < MinimumConfidence ||
                    now - chargedAt > MaximumChargeDuration)
                {
                    CancelCharge();
                }
                else if (Y(chargingWrist) <= releaseLine)
                {
                    commands.RequestRelease();
                    chargeSequence = 0;
                    chargingWrist = -1;
                    releaseUntil = now + 0.4;
                    motion = VisionMotionPhase.Release;
                    float captureAge = sample[sample.Length - 1];
                    Debug.Log(captureAge < 0 ? "[AiBA][NAT-01] Motion release accepted." :
                        $"[AiBA][NAT-01] Motion release accepted. Camera frame age {captureAge * 1000:F0} ms.");
                }
                else motion = VisionMotionPhase.Charging;
            }
            else if (commands.IsSessionActive && !commands.IsSessionPaused && now >= releaseUntil)
            {
                bool inPocket = Y(wrist) >= pocketTop && Mathf.Abs(X(wrist) - center) <= pocketWidth;
                if (!inPocket) pocketAt = 0;
                else if (pocketAt == 0) pocketAt = now;
                else if (now - pocketAt >= ReadyHoldDuration && !commands.IsHoldingCharge)
                {
                    var command = commands.RequestBeginCharge();
                    if (command.sequence != 0 && commands.IsHoldingCharge)
                    {
                        chargeSequence = command.sequence;
                        chargedAt = now;
                        chargingWrist = wrist;
                        motion = VisionMotionPhase.Charging;
                    }
                    pocketAt = 0;
                }
            }

            Publish(VisionSessionState.TrackingActive, motion,
                Mathf.Min(Confidence(0), Confidence(1), Confidence(2), Confidence(wrist)));
        }

        private float X(int index) => sample[index * 3];
        private float Y(int index) => sample[index * 3 + 1];
        private float Confidence(int index) => sample[index * 3 + 2];
        private Vector2? PreviewWrist(int index) => Confidence(index) >= MinimumConfidence
            ? new Vector2(1f - X(index), Y(index)) : null;

        private bool OwnsCharge() => chargeSequence != 0 && commands.IsHoldingCharge &&
            commands.CurrentRunId == runId && commands.LastCommandSequence == chargeSequence;

        private void CancelCharge()
        {
            if (OwnsCharge()) commands.RequestCancelCharge();
            chargeSequence = 0;
            chargingWrist = -1;
            pocketAt = 0;
        }

        private void StopTracking(VisionSessionState nextState)
        {
            CancelCharge();
            calibrated = false;
            calibrationAt = 0;
            releaseUntil = 0;
            guide.ClearPoseGuide();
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
            Vector2 Point(int index) => new Vector2(X(index), 1f - Y(index));
            var chest = (Point(1) + Point(2)) * 0.5f;
            var hips = (Point(7) + Point(8)) * 0.5f;
            return new[] { chest, Point(2), Point(4), Point(6), Point(1), Point(3), Point(5),
                Vector2.Lerp(chest, hips, 0.5f), hips };
        }

        private void Publish(VisionSessionState nextState, VisionMotionPhase motion = VisionMotionPhase.Ready,
            float confidence = 0f, float progress = 0f)
        {
            if (state != nextState) Debug.Log($"[AiBA][NAT-01] {nextState}");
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
