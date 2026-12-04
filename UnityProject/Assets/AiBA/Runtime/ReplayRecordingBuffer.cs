using System;
using System.Collections.Generic;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    [Serializable]
    public struct ReplayFrameRecord
    {
        public int tick;
        public Vector3 ballPosition;
        public bool ballInFlight;
        public int level;
        public int totalScore;
        public int remainingTicks;
        public RackRushPhase phase;
        public bool isSwishEvent;
        public Vector2[] skeletonPoints;
        public Color32[] cameraPixels;
    }

    /// <summary>
    /// Deterministic replay buffer & Replay Camera Director for UNI-05.
    /// Produces identical replay frame sequences and smooth broadcast/swish camera arcs
    /// for any fixed Rack Rush run.
    /// </summary>
    public sealed class ReplayRecordingBuffer
    {
        public const int CameraWidth = 54;
        public const int CameraHeight = 72;

        private readonly List<ReplayFrameRecord> frames = new List<ReplayFrameRecord>();

        public long RunId { get; private set; }
        public int TicksPerSecond { get; private set; } = 60;
        public IReadOnlyList<ReplayFrameRecord> Frames => frames;

        public void BeginRecording(long runId, int ticksPerSecond = 60)
        {
            RunId = runId;
            TicksPerSecond = Mathf.Max(1, ticksPerSecond);
            frames.Clear();
        }

        public void RecordSnapshot(RackRushSnapshot snapshot, bool isSwishEvent, Vector2[] skeletonPoints, Color32[] cameraPixels = null)
        {
            Vector2[] copy = null;
            if (skeletonPoints != null && skeletonPoints.Length > 0)
            {
                copy = new Vector2[skeletonPoints.Length];
                Array.Copy(skeletonPoints, copy, skeletonPoints.Length);
            }

            frames.Add(new ReplayFrameRecord
            {
                tick = snapshot.tick,
                ballPosition = RackRushScenePresenter.ToVector3(snapshot.ballPosition),
                ballInFlight = snapshot.phase == RackRushPhase.Flight || snapshot.phase == RackRushPhase.WaitingForBall,
                level = snapshot.level,
                totalScore = snapshot.totalScore,
                remainingTicks = snapshot.remainingTicks,
                phase = snapshot.phase,
                isSwishEvent = isSwishEvent,
                skeletonPoints = copy,
                cameraPixels = cameraPixels
            });
        }

        public ReplayRecordingBuffer CopyWindow(int first, int end, int framesPerSecond)
        {
            var window = new ReplayRecordingBuffer();
            window.BeginRecording(RunId, framesPerSecond);
            int stride = Mathf.Max(1, TicksPerSecond / framesPerSecond);
            for (int i = first; i < end; i += stride)
                window.frames.Add(frames[i]);
            return window;
        }

        /// <summary>
        /// Deterministic replay camera: smoothly transitions from shooter follow angle
        /// to elevated side-orbit tracking the ball into the rim on swish moments.
        /// </summary>
        public static void ComputeReplayCameraPose(ReplayFrameRecord frame, float normalizedT, out Vector3 camPos, out Vector3 lookAt, out float fov)
        {
            float t = Mathf.Clamp01(normalizedT);
            Vector3 hoop = TrainingGymConfig.HoopCenter;
            Vector3 startPos = new Vector3(0.6f, 2.85f, 4.1f);
            Vector3 orbitPos = new Vector3(3.4f, 3.35f, -3.2f);
            camPos = Vector3.Lerp(startPos, orbitPos, Mathf.SmoothStep(0f, 1f, t));

            Vector3 target = frame.ballInFlight
                ? Vector3.Lerp(frame.ballPosition, hoop, 0.35f)
                : Vector3.Lerp(new Vector3(0f, 1.8f, -0.5f), hoop, 0.65f);
            lookAt = target;
            fov = Mathf.Lerp(58f, 46f, t);
        }
    }
}
