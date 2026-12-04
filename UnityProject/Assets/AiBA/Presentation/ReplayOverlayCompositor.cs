using System;
using System.Collections;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// UNI-05 replay frame compositor.
    /// Renders Replay Camera + Scorecard footer + Skeleton overlay + privacy-gated Camera PIP
    /// and submits composed RGBA32 frames & PCM audio buffers to INativeExportSink (NAT-02).
    /// </summary>
    public sealed class ReplayOverlayCompositor : MonoBehaviour
    {
        private static readonly (int a, int b)[] SkeletonEdges =
        {
            (0, 1), (1, 2), (2, 3), // right arm: shoulder -> elbow -> wrist -> hand
            (0, 4), (4, 5), (5, 6), // left arm
            (0, 7), (7, 8)          // torso spine
        };

        public ExportResult ExportReplay(
            Camera replayCamera,
            Transform flightBall,
            ReplayRecordingBuffer buffer,
            ExportSessionSpec spec,
            INativeExportSink sink,
            Action<int, Texture2D> onFrameComposed = null)
        {
            ExportResult result = default;
            var operation = ComposeReplay(replayCamera, flightBall, buffer, spec, sink, value => result = value, onFrameComposed);
            using (operation as IDisposable)
                while (operation.MoveNext()) { }
            return result;
        }

        public IEnumerator ComposeReplay(Camera replayCamera, Transform flightBall, ReplayRecordingBuffer buffer,
            ExportSessionSpec spec, INativeExportSink sink, Action<ExportResult> complete,
            Action<int, Texture2D> onFrameComposed = null)
        {
            if (replayCamera == null || buffer == null || sink == null || buffer.Frames.Count == 0)
            {
                complete(Failure("Replay is unavailable."));
                yield break;
            }

            if (!sink.BeginExport(spec))
            {
                complete(Failure("Unable to start video export."));
                yield break;
            }

            int w = Mathf.Max(160, spec.width);
            int h = Mathf.Max(160, spec.height);
            int fps = Mathf.Max(1, spec.fps);
            bool includeAudio = spec.audioSampleRateHz > 0 && spec.audioChannels > 0;
            int samplesPerFrame = includeAudio ? Mathf.Max(1, spec.audioSampleRateHz / fps) : 0;
            float[] silencePcm = includeAudio ? new float[samplesPerFrame * spec.audioChannels] : null;

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var frameTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var fileSink = sink as IReplayFileExportSink;
            var streamingSink = sink as IReplayStreamingExportSink;
            bool finished = false;

            try
            {
                int count = buffer.Frames.Count;
                for (int i = 0; i < count; i++)
                {
                    ReplayFrameRecord rec = buffer.Frames[i];
                    float normT = count > 1 ? i / (float)(count - 1) : 1f;

                    RenderReplayFrame(replayCamera, flightBall, rec, normT, rt, frameTex);

                    // 1. Privacy-gated Camera PIP box (bottom-left)
                    bool pipDrawn = false;
                    int pipW = Mathf.RoundToInt(w * 0.20f);
                    int pipH = pipW * ReplayRecordingBuffer.CameraHeight / ReplayRecordingBuffer.CameraWidth;
                    int pipX = 18;
                    int pipY = 58;
                    if (spec.includeCameraPip && rec.cameraPixels != null)
                    {
                        int sourceW = ReplayRecordingBuffer.CameraWidth, sourceH = ReplayRecordingBuffer.CameraHeight;
                        var output = frameTex.GetRawTextureData<Color32>();
                        for (int y = 0; y < pipH; y++)
                            for (int x = 0; x < pipW; x++)
                                output[(pipY + y) * w + pipX + x] = rec.cameraPixels[y * sourceH / pipH * sourceW + x * sourceW / pipW];
                        DrawRectBorder(frameTex, pipX, pipY, pipW, pipH, 3, new Color32(255, 212, 76, 255));
                        pipDrawn = true;
                    }

                    // 2. Skeleton overlay (always drawn when enabled & landmarks exist, even when PIP is hidden!)
                    bool skeletonDrawn = false;
                    if (spec.includeSkeletonOverlay && rec.skeletonPoints != null && rec.skeletonPoints.Length >= 9)
                    {
                        if (!pipDrawn)
                        {
                            // Subtle dark backing for skeleton-only privacy mode (no camera face feed)
                            DrawFilledRect(frameTex, pipX, pipY, pipW, pipH, new Color32(18, 22, 30, 255));
                            DrawRectBorder(frameTex, pipX, pipY, pipW, pipH, 2, new Color32(64, 218, 245, 255));
                        }
                        DrawSkeleton(frameTex, pipX, pipY, pipW, pipH, rec.skeletonPoints,
                            rec.isSwishEvent ? new Color32(72, 238, 128, 255) : new Color32(64, 224, 248, 255));
                        skeletonDrawn = true;
                    }

                    // 3. Scorecard footer bar
                    DrawFilledRect(frameTex, 0, 0, w, 44, new Color32(18, 22, 32, 255));
                    // Accent gold strip proportional to score
                    int scoreBarW = Mathf.Clamp(Mathf.RoundToInt(w * Mathf.Clamp01(rec.totalScore / 20f)), 24, w - 32);
                    DrawFilledRect(frameTex, 16, 10, scoreBarW, 8, new Color32(255, 210, 72, 255));

                    frameTex.Apply(false);
                    onFrameComposed?.Invoke(i, frameTex);

                    double pts = i / (double)fps;
                    if (streamingSink == null)
                    {
                        if (!sink.SubmitVideoFrame(i, pts, frameTex, pipDrawn, skeletonDrawn) ||
                            (includeAudio && !sink.SubmitAudioSamples(silencePcm, samplesPerFrame, pts)))
                        {
                            complete(Failure($"Replay frame {i + 1} could not be exported."));
                            yield break;
                        }
                    }
                    else
                    {
                        double deadline = Time.realtimeSinceStartupAsDouble + 3;
                        ReplayWriteResult result;
                        do
                        {
                            result = streamingSink.WriteVideoFrame(i, frameTex, pipDrawn);
                            if (result != ReplayWriteResult.Busy) break;
                            yield return null;
                        } while (Time.realtimeSinceStartupAsDouble < deadline);
                        if (result != ReplayWriteResult.Accepted)
                        {
                            complete(Failure(streamingSink.LastWriteError ?? $"Video encoder timed out at frame {i + 1}."));
                            yield break;
                        }

                        if (includeAudio)
                        {
                            deadline = Time.realtimeSinceStartupAsDouble + 3;
                            do
                            {
                                result = streamingSink.WriteAudioSamples(silencePcm, samplesPerFrame);
                                if (result != ReplayWriteResult.Busy) break;
                                yield return null;
                            } while (Time.realtimeSinceStartupAsDouble < deadline);
                            if (result != ReplayWriteResult.Accepted)
                            {
                                complete(Failure(streamingSink.LastWriteError ?? $"Audio encoder timed out at frame {i + 1}."));
                                yield break;
                            }
                        }
                    }
                    if (fileSink != null) yield return null;
                }

                if (fileSink == null)
                {
                    complete(sink.EndExport());
                    yield break;
                }
                if (!fileSink.BeginFinishing())
                {
                    complete(Failure("Unable to finish the video."));
                    yield break;
                }

                ExportResult finalResult;
                double finishDeadline = Time.realtimeSinceStartupAsDouble + 10;
                while (!fileSink.TryGetResult(out finalResult))
                {
                    if (Time.realtimeSinceStartupAsDouble > finishDeadline)
                    {
                        complete(Failure("The video took too long to finish."));
                        yield break;
                    }
                    yield return null;
                }
                finished = true;
                complete(finalResult);
            }
            finally
            {
                if (!finished) fileSink?.CancelExport();
                rt.Release();
                DestroyImmediate(frameTex);
                DestroyImmediate(rt);
            }
        }

        private static ExportResult Failure(string message) => new ExportResult
        {
            outcome = ExportOutcome.Failed,
            errorReason = message
        };

        private static void RenderReplayFrame(Camera camera, Transform ball, ReplayFrameRecord record,
            float timeFraction, RenderTexture target, Texture2D frame)
        {
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var previousPosition = camera.transform.position;
            var previousRotation = camera.transform.rotation;
            float previousFov = camera.fieldOfView;
            float previousAspect = camera.aspect;
            bool previousBallActive = ball != null && ball.gameObject.activeSelf;
            var previousBallPosition = ball != null ? ball.position : default;
            try
            {
                if (ball != null)
                {
                    ball.gameObject.SetActive(record.ballInFlight);
                    ball.position = record.ballPosition;
                }
                ReplayRecordingBuffer.ComputeReplayCameraPose(record, timeFraction, out var position, out var lookAt, out var fov);
                camera.transform.position = position;
                camera.transform.LookAt(lookAt, Vector3.up);
                camera.fieldOfView = fov;
                camera.targetTexture = target;
                camera.aspect = target.width / (float)target.height;
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.fieldOfView = previousFov;
                if (ball != null)
                {
                    ball.position = previousBallPosition;
                    ball.gameObject.SetActive(previousBallActive);
                }
            }
        }

        private static void DrawSkeleton(Texture2D tex, int bx, int by, int bw, int bh, Vector2[] pts, Color32 color)
        {
            foreach (var (a, b) in SkeletonEdges)
            {
                if (a >= pts.Length || b >= pts.Length) continue;
                int x0 = bx + Mathf.RoundToInt(Mathf.Clamp01(pts[a].x) * (bw - 16)) + 8;
                int y0 = by + Mathf.RoundToInt(Mathf.Clamp01(pts[a].y) * (bh - 16)) + 8;
                int x1 = bx + Mathf.RoundToInt(Mathf.Clamp01(pts[b].x) * (bw - 16)) + 8;
                int y1 = by + Mathf.RoundToInt(Mathf.Clamp01(pts[b].y) * (bh - 16)) + 8;
                DrawLine(tex, x0, y0, x1, y1, color);
            }
            for (int i = 0; i < Mathf.Min(pts.Length, 9); i++)
            {
                int px = bx + Mathf.RoundToInt(Mathf.Clamp01(pts[i].x) * (bw - 16)) + 8;
                int py = by + Mathf.RoundToInt(Mathf.Clamp01(pts[i].y) * (bh - 16)) + 8;
                DrawFilledRect(tex, px - 3, py - 3, 6, 6, new Color32(255, 255, 255, 255));
            }
        }

        private static void DrawFilledRect(Texture2D tex, int x, int y, int w, int h, Color32 color)
        {
            int x0 = Mathf.Clamp(x, 0, tex.width);
            int y0 = Mathf.Clamp(y, 0, tex.height);
            int x1 = Mathf.Clamp(x + w, 0, tex.width);
            int y1 = Mathf.Clamp(y + h, 0, tex.height);
            for (int py = y0; py < y1; py++)
                for (int px = x0; px < x1; px++)
                    tex.SetPixel(px, py, color);
        }

        private static void DrawRectBorder(Texture2D tex, int x, int y, int w, int h, int t, Color32 color)
        {
            DrawFilledRect(tex, x, y, w, t, color);
            DrawFilledRect(tex, x, y + h - t, w, t, color);
            DrawFilledRect(tex, x, y, t, h, color);
            DrawFilledRect(tex, x + w - t, y, t, h, color);
        }

        private static void DrawLine(Texture2D tex, int x0, int y0, int x1, int y1, Color32 color)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                DrawFilledRect(tex, px - 1, py - 1, 3, 3, color);
            }
        }
    }
}
