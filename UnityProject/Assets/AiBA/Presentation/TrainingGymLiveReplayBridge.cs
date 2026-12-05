using System;
using System.Collections;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    public sealed class TrainingGymLiveReplayBridge : MonoBehaviour
    {
        private const int ExportFps = 30;
        private const int ClipSeconds = 4;
        private static Func<IReplayFileExportSink> createExportSink;
        private TrainingGymRackRushDriver driver;
        private VisionGuideController guide;
        private ReplayOverlayCompositor compositor;
        private IEnumerator export;
        private IReplayFileExportSink nativeExportSink;
        private string readyPath;
        private bool subscribed, sharing;
        private int lastRelease = -1, lastMake = -1;
        private ReplayRecordingBuffer highlight;

        public ReplayRecordingBuffer Buffer { get; } = new ReplayRecordingBuffer();
        public string LastExportStatus { get; private set; } = string.Empty;
        public bool IncludeCameraPip { get; private set; }
        public bool IsPipLockedOffByCollapse => guide != null && guide.Model.UserPrefersCollapsedStrip;
        public string PipToggleLabel => IncludeCameraPip ? "Camera in video: On" : "Camera in video: Off";
        public bool CanToggleCameraPip { get; private set; }
        private IReplayFileExportSink NativeExportSink => nativeExportSink ??= createExportSink?.Invoke();
        public bool SupportsReplayExport => Application.platform == RuntimePlatform.IPhonePlayer || createExportSink != null;
        public bool ShowReplayAction => SupportsReplayExport && highlight != null;
        public string ReplayAvailabilityNote => !SupportsReplayExport ? string.Empty :
            highlight == null ? "No shot recorded. Release a shot in the next run to make a replay." :
            !CanToggleCameraPip ? "No camera in this clip. Keep Motion Camera open when shooting." : string.Empty;

        public void ToggleCameraPip()
        {
            if (export != null || sharing || !CanToggleCameraPip || IsPipLockedOffByCollapse) return;
            IncludeCameraPip = !IncludeCameraPip;
            readyPath = null;
            LastExportStatus = IncludeCameraPip ? "Video will include the camera." : "Camera hidden from video.";
        }

        public static void RegisterExportSink(Func<IReplayFileExportSink> factory) => createExportSink = factory;
        public string ReplayActionLabel => export != null ? "Cancel Export" :
            string.IsNullOrEmpty(readyPath) ? "Export Video" : "Share Video";

        public void Initialize(TrainingGymRackRushDriver liveDriver, VisionGuideController visionGuide)
        {
            driver = liveDriver;
            guide = visionGuide;
            compositor = GetComponent<ReplayOverlayCompositor>() ?? gameObject.AddComponent<ReplayOverlayCompositor>();
        }

        public void PrepareForModeWithoutRackRushReplay()
        {
            CancelExport();
            Buffer.BeginRecording(Buffer.RunId + 1, 60);
            guide?.ClearReplayPreview();
            lastRelease = lastMake = -1;
            highlight = null;
            CanToggleCameraPip = IncludeCameraPip = false;
            readyPath = null;
            LastExportStatus = string.Empty;
        }

        private void Start()
        {
            if (driver?.Session == null) return;
            driver.Session.SnapshotPublished += RecordSnapshot;
            driver.Session.NoticePublished += RecordNotice;
            subscribed = true;
        }

        private void OnDestroy()
        {
            CancelExport();
            if (!subscribed || driver == null) return;
            driver.Session.SnapshotPublished -= RecordSnapshot;
            driver.Session.NoticePublished -= RecordNotice;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelExport();
        }

        private void RecordNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.BallReleased) lastRelease = Buffer.Frames.Count - 1;
            else if (notice.kind == RackRushEvent.ShotResolved && notice.made)
                lastMake = Buffer.Frames.Count - 1;
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                highlight = CopyHighlight();
                if (highlight == null || IsPipLockedOffByCollapse) return;
                foreach (var frame in highlight.Frames)
                    if (frame.cameraPixels != null) { CanToggleCameraPip = true; break; }
            }
        }

        private void RecordSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != Buffer.RunId)
            {
                CancelExport();
                Buffer.BeginRecording(snapshot.runId, 60);
                guide.ClearReplayPreview();
                lastRelease = lastMake = -1;
                highlight = null;
                CanToggleCameraPip = IncludeCameraPip = false;
                readyPath = null;
                LastExportStatus = string.Empty;
            }
            if (snapshot.paused) return;
            var skeleton = guide.Model.State == VisionSessionState.TrackingActive ? guide.Model.LatestSkeleton : null;
            bool scored = Buffer.Frames.Count != 0 && snapshot.totalScore > Buffer.Frames[Buffer.Frames.Count - 1].totalScore;
            Buffer.RecordSnapshot(snapshot, scored, skeleton, guide.ReplayCameraPixels, driver.Session.BallInFlight);
        }

        public void ReplayAction(Camera camera, Transform flightBall)
        {
            if (export != null)
            {
                CancelExport();
                return;
            }
            if (sharing || highlight == null) return;
            var sink = NativeExportSink;
            if (sink == null)
            {
                LastExportStatus = "Video export is unavailable.";
                return;
            }
            if (!string.IsNullOrEmpty(readyPath))
            {
                sharing = sink.ShareFile(readyPath);
                LastExportStatus = sharing ? "Opening share sheet…" : "Unable to share the replay.";
                if (!sharing) readyPath = null;
                return;
            }
            var session = driver.Session;
            var spec = new ExportSessionSpec
            {
                width = 432,
                height = 768,
                fps = ExportFps,
                includeCameraPip = IncludeCameraPip && !IsPipLockedOffByCollapse,
                includeSkeletonOverlay = true,
                runId = Buffer.RunId,
                level = session.Current.level,
                finalScore = session.Current.totalScore,
                makes = session.Makes,
                attempts = session.Attempts
            };
            export = compositor.ComposeReplay(camera, flightBall, highlight, spec, sink, OnExportFinished);
            LastExportStatus = "Preparing replay…";
        }

        private ReplayRecordingBuffer CopyHighlight()
        {
            var frames = Buffer.Frames;
            int anchor = lastMake >= 0 ? lastMake : lastRelease;
            if (anchor < 0) return null;

            int clipLength = ClipSeconds * Buffer.TicksPerSecond;
            int first = Mathf.Max(0, anchor - clipLength * (lastMake >= 0 ? 3 : 1) / 4);
            int end = Mathf.Min(frames.Count, first + clipLength);
            return Buffer.CopyWindow(first, end, ExportFps);
        }

        private void Update()
        {
            if (export != null)
            {
                try
                {
                    if (!export.MoveNext()) DisposeExport();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    CancelExport();
                    LastExportStatus = "Unable to export the replay.";
                }
            }

            if (!sharing) return;
            switch (NativeExportSink.ShareState)
            {
                case 2: LastExportStatus = "Replay shared."; break;
                case 3: LastExportStatus = "Share canceled."; break;
                case -1: LastExportStatus = "Unable to open the share sheet."; break;
                default: return;
            }
            sharing = false;
        }

        private void OnExportFinished(ExportResult result)
        {
            readyPath = result.outputFilePath;
            LastExportStatus = result.outcome == ExportOutcome.Succeeded ? "Replay ready to share." : result.errorReason;
        }

        public void CancelExport()
        {
            if (export == null) return;
            DisposeExport();
            nativeExportSink?.CancelExport();
            LastExportStatus = "Export canceled.";
        }

        private void DisposeExport()
        {
            (export as IDisposable)?.Dispose();
            export = null;
        }
    }
}
