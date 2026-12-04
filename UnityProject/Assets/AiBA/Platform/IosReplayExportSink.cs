#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using AiBA.Presentation;
using AiBA.Runtime;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace AiBA.Platform
{
    internal sealed class IosReplayExportSink : IReplayFileExportSink
    {
        [DllImport("__Internal")] private static extern int AibaReplayBegin(string path, int width, int height, int fps, int sampleRate, int channels);
        [DllImport("__Internal")] private static extern int AibaReplayVideo(IntPtr rgb, int length, int index, int fps);
        [DllImport("__Internal")] private static extern int AibaReplayAudio([In] float[] pcm, int frames, long offset);
        [DllImport("__Internal")] private static extern int AibaReplayFinish(int frames, int fps);
        [DllImport("__Internal")] private static extern int AibaReplayPoll();
        [DllImport("__Internal")] private static extern void AibaReplayCancel();
        [DllImport("__Internal")] private static extern int AibaReplayShare(string path);
        [DllImport("__Internal")] private static extern int AibaReplayShareState();

        private bool active;
        private string outputPath;
        private string previousPath;
        private ExportSessionSpec spec;
        private int videoFrames, audioFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Connect()
        {
            var bridge = UnityEngine.Object.FindFirstObjectByType<TrainingGymLiveReplayBridge>();
            if (bridge != null) bridge.NativeExportSink = new IosReplayExportSink();
        }

        public int ShareState => AibaReplayShareState();

        public bool BeginExport(ExportSessionSpec request)
        {
            if (active || ShareState == 1) return false;
            string directory = Path.Combine(Application.temporaryCachePath, "AiBA-Replays");
            try
            {
                Directory.CreateDirectory(directory);
                foreach (string old in Directory.GetFiles(directory, "Replay-*.mp4"))
                    if (old != previousPath) File.Delete(old);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[AiBA][NAT-02] Replay storage unavailable: {error.GetType().Name}.");
                return false;
            }

            outputPath = Path.Combine(directory, $"Replay-{Guid.NewGuid():N}.mp4");
            spec = request;
            videoFrames = audioFrames = 0;
            active = AibaReplayBegin(outputPath, spec.width, spec.height, spec.fps,
                spec.audioSampleRateHz, spec.audioChannels) != 0;
            return active;
        }

        public unsafe bool SubmitVideoFrame(int frameIndex, double ptsSeconds, Texture2D frame,
            bool pipWasIncluded, bool skeletonWasIncluded)
        {
            if (!active || frameIndex != videoFrames || frame.format != TextureFormat.RGB24 ||
                (pipWasIncluded && !spec.includeCameraPip)) return false;
            var bytes = frame.GetRawTextureData<byte>();
            if (AibaReplayVideo((IntPtr)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(bytes), bytes.Length,
                frameIndex, spec.fps) == 0) return false;
            videoFrames++;
            return true;
        }

        public bool SubmitAudioSamples(float[] pcm, int sampleFrames, double ptsSeconds)
        {
            if (!active || pcm == null || sampleFrames <= 0 || pcm.Length < sampleFrames * spec.audioChannels ||
                AibaReplayAudio(pcm, sampleFrames, audioFrames) == 0) return false;
            audioFrames += sampleFrames;
            return true;
        }

        public bool BeginFinishing() => active && AibaReplayFinish(videoFrames, spec.fps) != 0;

        public bool TryGetResult(out ExportResult result)
        {
            result = default;
            if (!active) return true;
            int status = AibaReplayPoll();
            if (status == 0) return false;
            active = false;
            if (status > 0)
            {
                previousPath = outputPath;
                result = new ExportResult { outcome = ExportOutcome.Succeeded, outputFilePath = outputPath,
                    totalVideoFrames = videoFrames, totalAudioSamples = audioFrames };
                Debug.Log($"[AiBA][NAT-02] Exported {videoFrames} video frames.");
            }
            else result = Failure("The video could not be saved.");
            return true;
        }

        public ExportResult EndExport()
        {
            if (BeginFinishing())
            {
                var deadline = DateTime.UtcNow.AddSeconds(3);
                do
                {
                    if (TryGetResult(out var result)) return result;
                    Thread.Sleep(5);
                } while (DateTime.UtcNow < deadline);
            }
            CancelExport();
            return Failure("The video could not be saved.");
        }

        public void CancelExport()
        {
            if (!active) return;
            AibaReplayCancel();
            active = false;
        }

        public bool ShareFile(string path) => !string.IsNullOrEmpty(path) && AibaReplayShare(path) != 0;

        private static ExportResult Failure(string reason) => new ExportResult
        {
            outcome = ExportOutcome.Failed,
            errorReason = reason
        };
    }
}
#endif
