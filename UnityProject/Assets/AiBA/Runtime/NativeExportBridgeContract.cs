using System;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum ExportOutcome
    {
        Succeeded = 0,
        Canceled = 1,
        Failed = 2
    }

    [Serializable]
    public struct ExportSessionSpec
    {
        public int width;
        public int height;
        public int fps;
        public int audioSampleRateHz;
        public int audioChannels;
        public bool includeCameraPip;
        public bool includeSkeletonOverlay;
        public long runId;
        public int level;
        public int finalScore;
        public int makes;
        public int attempts;
    }

    [Serializable]
    public struct ExportResult
    {
        public ExportOutcome outcome;
        public string outputFilePath;
        public int totalVideoFrames;
        public int totalAudioSamples;
        public string errorReason;
    }

    /// <summary>
    /// Explicit video-frame and PCM-audio handoff contract from UNI-05 (ReplayOverlayCompositor)
    /// to NAT-02 (native iOS AVAssetWriter + UIActivityViewController share bridge).
    /// </summary>
    public interface INativeExportSink
    {
        bool BeginExport(ExportSessionSpec spec);
        bool SubmitVideoFrame(int frameIndex, double ptsSeconds, Texture2D composedRgb24Frame, bool pipWasIncluded, bool skeletonWasIncluded);
        bool SubmitAudioSamples(float[] interleavedPcm, int sampleFrames, double ptsSeconds);
        ExportResult EndExport();
    }
    public interface IReplayFileExportSink : INativeExportSink
    {
        bool BeginFinishing();
        bool TryGetResult(out ExportResult result);
        void CancelExport();
        bool ShareFile(string path);
        // 0 = idle, 1 = open, 2 = completed, 3 = dismissed, -1 = failed.
        int ShareState { get; }
    }
    public enum ReplayWriteResult
    {
        Failed = 0,
        Accepted = 1,
        Busy = 2
    }

    public interface IReplayStreamingExportSink : IReplayFileExportSink
    {
        ReplayWriteResult WriteVideoFrame(int index, Texture2D rgbaFrame, bool pipWasIncluded);
        ReplayWriteResult WriteAudioSamples(float[] pcm, int sampleFrames);
        string LastWriteError { get; }
    }
}
