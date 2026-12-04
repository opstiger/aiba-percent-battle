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
        private bool subscribed, sharing, pendingMake;

        public ReplayRecordingBuffer Buffer { get; } = new ReplayRecordingBuffer();
        public string LastExportStatus { get; private set; } = string.Empty;
        public bool IncludeCameraPip { get; set; } = true;
        public bool IsPipLockedOffByCollapse =>
            guide != null &&
            guide.Model.State == VisionSessionState.TrackingActive &&
            !guide.Model.ShouldExportCameraPip;
        public bool EffectiveIncludeCameraPip =>
            IncludeCameraPip && !IsPipLockedOffByCollapse;
        public string PipToggleLabel =>
            IsPipLockedOffByCollapse
                ? "Camera PIP: OFF (Collapsed)"
                : (IncludeCameraPip ? "Camera PIP: ON (Face + Skel)" : "Camera PIP: OFF (Skeleton Only)");
        private IReplayFileExportSink NativeExportSink => nativeExportSink ??= createExportSink?.Invoke();
        public bool ShowReplayAction => Application.platform == RuntimePlatform.IPhonePlayer || createExportSink != null;

        public void ToggleCameraPip()
        {
            if (export != null || sharing) return;
            if (IsPipLockedOffByCollapse)
            {
                guide.SetCollapsed(false);
                IncludeCameraPip = true;
            }
            else
            {
                IncludeCameraPip = !IncludeCameraPip;
            }
            // Invalidate previously exported file so the next export reflects the new PIP privacy choice.
            readyPath = null;
            LastExportStatus = EffectiveIncludeCameraPip
                ? "Replay PIP enabled (Face + Skeleton)."
                : "Replay PIP hidden (Skeleton Only).";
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
            if (notice.kind == RackRushEvent.ShotResolved && notice.made) pendingMake = true;
        }

        private void RecordSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != Buffer.RunId)
            {
                CancelExport();
                Buffer.BeginRecording(snapshot.runId, 60);
                pendingMake = false;
                readyPath = null;
                LastExportStatus = string.Empty;
            }
            if (snapshot.paused) return;
            var skeleton = guide.Model.State == VisionSessionState.TrackingActive ? guide.Model.LatestSkeleton : null;
            Buffer.RecordSnapshot(snapshot, pendingMake, skeleton);
            pendingMake = false;
        }

        public void ReplayAction(Camera camera, Transform flightBall)
        {
            if (export != null)
            {
                CancelExport();
                return;
            }
            if (sharing) return;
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
            var highlight = CopyHighlight();
            if (highlight == null)
            {
                LastExportStatus = "Take a shot to create a replay.";
                return;
            }
            var session = driver.Session;
            var spec = new ExportSessionSpec
            {
                width = 432,
                height = 768,
                fps = ExportFps,
                includeCameraPip = EffectiveIncludeCameraPip,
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
            int lastFlight = -1;
            int lastMake = -1;
            for (int i = 0; i < frames.Count; i++)
            {
                if (frames[i].ballInFlight) lastFlight = i;
                if (frames[i].isSwishEvent) lastMake = i;
            }
            int anchor = lastMake >= 0 ? lastMake : lastFlight;
            if (anchor < 0) return null;

            int clipLength = ClipSeconds * Buffer.TicksPerSecond;
            int first = Mathf.Max(0, anchor - clipLength * 3 / 4);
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
