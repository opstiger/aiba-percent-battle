using System;
using System.IO;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    [Serializable]
    public sealed class RackRushSamplePayload
    {
        public string schemaVersion = "";
        public string baselineWebSha = "";
        public int ticksPerSecond = 60;
        public CourtPoint hoopCenter = default;
        public double rimCenterlineRadius = 0;
        public double rimTubeRadius = 0;
        public double ballRadius = 0;
        public RackRushCommand[] commands = Array.Empty<RackRushCommand>();
        public RackRushSnapshot[] snapshots = Array.Empty<RackRushSnapshot>();
        public RackRushNotice[] events = Array.Empty<RackRushNotice>();
    }

    /// <summary>
    /// Loads CTR-01 playback sample JSON and drives RackRushScenePresenter at 60 ticks/sec
    /// with smooth display-rate ball interpolation between Flight snapshots.
    /// </summary>
    public sealed class RackRushSampleReplayer : MonoBehaviour
    {
        [SerializeField] private RackRushScenePresenter presenter;
        [SerializeField] private TextAsset embeddedSampleJson;
        [SerializeField] private bool autoPlayOnStart = true;

        private RackRushSamplePayload sample;
        private bool isPlaying;
        private float currentTick;
        private int nextSnapshotIndex;
        private int nextEventIndex;
        private long playbackRunOffset;

        public bool IsPlaying => isPlaying;
        public float CurrentTick => currentTick;
        public RackRushSamplePayload LoadedSample => sample;

        private void Start()
        {
            if (presenter == null) presenter = GetComponent<RackRushScenePresenter>();
            if (LoadDefaultSample() && autoPlayOnStart)
            {
                StartReplay();
            }
        }

        private void Update()
        {
            if (!isPlaying || sample == null || presenter == null) return;
            int tps = Mathf.Max(1, sample.ticksPerSecond);
            AdvanceToTick(currentTick + Time.deltaTime * tps);
        }

        public bool LoadDefaultSample()
        {
            string json = null;
            string editorPath = Path.Combine(Application.dataPath, "..", "TestData", "rack-rush-contract-v0.1.0.json");
            if (File.Exists(editorPath))
            {
                json = File.ReadAllText(editorPath);
            }
            else if (embeddedSampleJson != null)
            {
                json = embeddedSampleJson.text;
            }

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning("[AiBA][UNI-02] Sample JSON not found.");
                return false;
            }

            return LoadFromJson(json);
        }

        public bool LoadFromJson(string json)
        {
            sample = JsonUtility.FromJson<RackRushSamplePayload>(json);
            return sample != null && sample.snapshots != null && sample.snapshots.Length > 0;
        }

        public void StartReplay()
        {
            if (presenter == null) presenter = GetComponent<RackRushScenePresenter>();
            if (sample == null && !LoadDefaultSample()) return;
            if (presenter == null || sample == null) return;

            playbackRunOffset++;
            long runId = Math.Max(1, sample.snapshots[0].runId) + (playbackRunOffset - 1);
            presenter.BeginRun(runId, sample.ticksPerSecond);
            currentTick = 0f;
            nextSnapshotIndex = 0;
            nextEventIndex = 0;
            isPlaying = true;
            AdvanceToTick(0f);
        }

        public void AdvanceToTick(float targetTick)
        {
            if (sample == null || presenter == null) return;
            currentTick = targetTick;
            long activeRunId = presenter.ActiveRunId;

            while (nextEventIndex < sample.events.Length && sample.events[nextEventIndex].tick <= currentTick)
            {
                var ev = sample.events[nextEventIndex++];
                ev.runId = activeRunId;
                presenter.TryApplyNotice(ev);
            }

            while (nextSnapshotIndex < sample.snapshots.Length && sample.snapshots[nextSnapshotIndex].tick <= currentTick)
            {
                var snap = sample.snapshots[nextSnapshotIndex++];
                snap.runId = activeRunId;
                presenter.TryApplySnapshot(snap);
            }

            // Smoothly interpolate ball position between consecutive Flight snapshots
            if (nextSnapshotIndex > 0 && nextSnapshotIndex < sample.snapshots.Length)
            {
                var prev = sample.snapshots[nextSnapshotIndex - 1];
                var next = sample.snapshots[nextSnapshotIndex];
                if (prev.phase == RackRushPhase.Flight && next.tick > prev.tick)
                {
                    float alpha = Mathf.Clamp01((currentTick - prev.tick) / (next.tick - prev.tick));
                    Vector3 p0 = RackRushScenePresenter.ToVector3(prev.ballPosition);
                    Vector3 p1 = RackRushScenePresenter.ToVector3(next.ballPosition);
                    presenter.SetInterpolatedBallPosition(Vector3.Lerp(p0, p1, alpha));
                }
            }

            int lastTick = sample.snapshots[sample.snapshots.Length - 1].tick;
            if (currentTick > lastTick + 90f)
            {
                isPlaying = false;
            }
        }
    }
}
