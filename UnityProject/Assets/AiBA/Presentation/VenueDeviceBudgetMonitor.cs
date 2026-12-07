using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace AiBA.Presentation
{
    /// <summary>
    /// AGY-S4 on-device iOS runtime budget monitor.
    /// Attach to Main Camera or persistent bootstrap object on iPhone to record real device
    /// frame-time P50/P95/P99, allocated memory peak, and venue-switch release deltas to JSON.
    /// </summary>
    public sealed class VenueDeviceBudgetMonitor : MonoBehaviour
    {
        [SerializeField] private int sampleWindowFrames = 180;
        private readonly List<float> frameMs = new List<float>(256);
        private string currentVenue = "unknown";
        private float peakAllocMiB;

        [Serializable]
        private class DeviceVenueSample
        {
            public string venue;
            public string deviceModel;
            public string graphicsDevice;
            public string resolution;
            public float p50Ms;
            public float p95Ms;
            public float p99Ms;
            public float peakAllocMiB;
            public float currentAllocMiB;
            public string timestampUtc;
        }

        public void BeginVenueSample(string venueId)
        {
            currentVenue = string.IsNullOrEmpty(venueId) ? "unknown" : venueId;
            frameMs.Clear();
            peakAllocMiB = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
        }

        private void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            if (ms > 0.1f && ms < 500f)
                frameMs.Add(ms);

            float alloc = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            if (alloc > peakAllocMiB) peakAllocMiB = alloc;

            if (frameMs.Count >= sampleWindowFrames)
            {
                FlushSample();
                frameMs.Clear();
            }
        }

        public void FlushSample()
        {
            if (frameMs.Count == 0) return;
            frameMs.Sort();
            var sample = new DeviceVenueSample
            {
                venue = currentVenue,
                deviceModel = SystemInfo.deviceModel,
                graphicsDevice = SystemInfo.graphicsDeviceName,
                resolution = $"{Screen.width}x{Screen.height}",
                p50Ms = Pct(0.50f),
                p95Ms = Pct(0.95f),
                p99Ms = Pct(0.99f),
                peakAllocMiB = (float)Math.Round(peakAllocMiB, 1),
                currentAllocMiB = (float)Math.Round(Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f), 1),
                timestampUtc = DateTime.UtcNow.ToString("o")
            };
            string outPath = Path.Combine(Application.persistentDataPath, "agy_s4_device_budget.jsonl");
            File.AppendAllText(outPath, JsonUtility.ToJson(sample) + "\n");
        }

        private float Pct(float p)
        {
            int idx = Mathf.Clamp(Mathf.CeilToInt(p * frameMs.Count) - 1, 0, frameMs.Count - 1);
            return (float)Math.Round(frameMs[idx], 2);
        }
    }
}
