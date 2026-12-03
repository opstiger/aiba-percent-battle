using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Automatically records live TrainingGymRackRushDriver runs into ReplayRecordingBuffer
    /// and exposes replay preview / NAT-02 INativeExportSink export entry from the Result page.
    /// </summary>
    public sealed class TrainingGymLiveReplayBridge : MonoBehaviour
    {
        private TrainingGymRackRushDriver liveDriver;
        private VisionGuideController visionGuide;
        private ReplayOverlayCompositor compositor;
        private bool subscribed;
        private long recordedRunId;
        private bool pendingSwishFlag;

        public ReplayRecordingBuffer Buffer { get; } = new ReplayRecordingBuffer();
        public bool IncludeCameraPipInExport { get; set; } = true;
        public string LastExportStatus { get; private set; } = string.Empty;

        /// <summary>NAT-02 native iOS exporter plugs in here.</summary>
        public INativeExportSink NativeExportSink { get; set; }

        public void Initialize(TrainingGymRackRushDriver driver, VisionGuideController guide)
        {
            liveDriver = driver;
            visionGuide = guide;
            compositor = GetComponent<ReplayOverlayCompositor>() ?? gameObject.AddComponent<ReplayOverlayCompositor>();
            TrySubscribe();
        }

        private void OnEnable() => TrySubscribe();

        private void OnDisable()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.SnapshotPublished -= HandleSnapshot;
                liveDriver.Session.NoticePublished -= HandleNotice;
                subscribed = false;
            }
        }

        private void TrySubscribe()
        {
            if (subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.SnapshotPublished += HandleSnapshot;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.ShotResolved && notice.made)
            {
                pendingSwishFlag = true;
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != recordedRunId)
            {
                recordedRunId = snapshot.runId;
                Buffer.BeginRecording(snapshot.runId, 60);
            }

            Vector2[] skel = visionGuide != null ? visionGuide.Model.LatestSkeleton : null;
            Buffer.RecordSnapshot(snapshot, pendingSwishFlag, skel);
            pendingSwishFlag = false;
        }

        public ExportResult TriggerExport(Camera replayCamera, Transform flightBall)
        {
            if (Buffer.Frames.Count == 0)
            {
                LastExportStatus = "No replay frames recorded yet.";
                return new ExportResult { outcome = ExportOutcome.Failed, errorReason = LastExportStatus };
            }

            bool allowPip = IncludeCameraPipInExport &&
                            (visionGuide == null || visionGuide.Model.State == VisionSessionState.Off || visionGuide.Model.ShouldExportCameraPip);
            var session = liveDriver != null ? liveDriver.Session : null;
            var spec = new ExportSessionSpec
            {
                width = 720,
                height = 1280,
                fps = 30,
                audioSampleRateHz = 48000,
                audioChannels = 2,
                includeCameraPip = allowPip,
                includeSkeletonOverlay = true,
                runId = recordedRunId,
                level = session != null ? session.Current.level : 1,
                finalScore = session != null ? session.Current.totalScore : 0,
                makes = session != null ? session.Makes : 0,
                attempts = session != null ? session.Attempts : 0
            };

            if (NativeExportSink == null)
            {
                LastExportStatus = $"Replay Ready ({Buffer.Frames.Count} frames, PIP={(allowPip ? "ON" : "OFF")}) · Waiting for NAT-02";
                return new ExportResult { outcome = ExportOutcome.Succeeded, totalVideoFrames = Buffer.Frames.Count };
            }

            var res = compositor.ExportReplay(replayCamera, flightBall, Buffer, spec, NativeExportSink);
            LastExportStatus = res.outcome == ExportOutcome.Succeeded
                ? $"Exported {res.totalVideoFrames} frames"
                : $"Export {res.outcome}: {res.errorReason}";
            return res;
        }
    }
}
