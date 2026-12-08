using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Presentation-side consumer of RackRushSnapshot and RackRushNotice (CTR-01 v0.1.0).
    /// Enforces monotonic runId, snapshot tick, and notice sequence guards so duplicate,
    /// out-of-order, or stale-run messages never re-drive the Unity scene or VFX.
    /// </summary>
    public sealed class RackRushScenePresenter : MonoBehaviour
    {
        [SerializeField] private Transform flightBallTransform;
        [SerializeField] private GameObject heldBallVisual;
        [SerializeField] private int ticksPerSecond = 60;

        public long ActiveRunId { get; private set; }
        public int LastAppliedSnapshotTick { get; private set; } = -1;
        public long LastAppliedEventSequence { get; private set; }

        public RackRushSnapshot CurrentSnapshot { get; private set; }
        public bool HasSnapshot { get; private set; }

        public int AppliedSnapshotCount { get; private set; }
        public int IgnoredSnapshotCount { get; private set; }
        public int AppliedNoticeCount { get; private set; }
        public int IgnoredNoticeCount { get; private set; }
        public int BallReleasedTriggerCount { get; private set; }
        public int ShotResolvedTriggerCount { get; private set; }

        public bool LastShotMade { get; private set; }
        public int LastShotPoints { get; private set; }
        public string LastEventBanner { get; private set; } = string.Empty;
        public float BannerRemainingSeconds { get; private set; }

        public float RemainingSeconds => HasSnapshot && ticksPerSecond > 0
            ? CurrentSnapshot.remainingTicks / (float)ticksPerSecond
            : 30f;

        public int Level => HasSnapshot ? CurrentSnapshot.level : 1;
        public int TotalScore => HasSnapshot ? CurrentSnapshot.totalScore : 0;
        public RackRushPhase Phase => HasSnapshot ? CurrentSnapshot.phase : RackRushPhase.Ready;
        public Transform FlightBallTransform => flightBallTransform;

        private void Update()
        {
            if (BannerRemainingSeconds > 0f)
            {
                BannerRemainingSeconds = Mathf.Max(0f, BannerRemainingSeconds - Time.deltaTime);
            }
        }

        public void BindSceneObjects(Transform flightBall, GameObject heldBall, int tps = 60)
        {
            flightBallTransform = flightBall;
            heldBallVisual = heldBall;
            ticksPerSecond = Mathf.Max(1, tps);
        }

        public bool BeginRun(long nextRunId, int tps = 60)
        {
            if (nextRunId <= ActiveRunId)
            {
                return false;
            }

            ActiveRunId = nextRunId;
            ticksPerSecond = Mathf.Max(1, tps);
            LastAppliedSnapshotTick = -1;
            LastAppliedEventSequence = 0;
            CurrentSnapshot = default;
            HasSnapshot = false;

            AppliedSnapshotCount = 0;
            IgnoredSnapshotCount = 0;
            AppliedNoticeCount = 0;
            IgnoredNoticeCount = 0;
            BallReleasedTriggerCount = 0;
            ShotResolvedTriggerCount = 0;
            LastShotMade = false;
            LastShotPoints = 0;
            LastEventBanner = string.Empty;
            BannerRemainingSeconds = 0f;

            SetFlightBallVisible(false);
            if (heldBallVisual != null) heldBallVisual.SetActive(true);
            return true;
        }

        public bool TryApplySnapshot(RackRushSnapshot snapshot)
        {
            if (ActiveRunId == 0 || snapshot.runId != ActiveRunId || snapshot.tick <= LastAppliedSnapshotTick)
            {
                IgnoredSnapshotCount++;
                return false;
            }

            LastAppliedSnapshotTick = snapshot.tick;
            CurrentSnapshot = snapshot;
            HasSnapshot = true;
            AppliedSnapshotCount++;

            ApplyBallVisual(ToVector3(snapshot.ballPosition), snapshot.phase);
            return true;
        }

        public bool TryApplyNotice(RackRushNotice notice)
        {
            if (ActiveRunId == 0 ||
                notice.runId != ActiveRunId ||
                notice.sequence <= LastAppliedEventSequence ||
                notice.tick < 0 ||
                notice.kind == RackRushEvent.Unspecified)
            {
                IgnoredNoticeCount++;
                return false;
            }

            LastAppliedEventSequence = notice.sequence;
            AppliedNoticeCount++;

            switch (notice.kind)
            {
                case RackRushEvent.BallReleased:
                    BallReleasedTriggerCount++;
                    ApplyBallVisual(ToVector3(notice.ballPosition), RackRushPhase.Flight);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    LastEventBanner = $"Shot #{notice.shotId} Released";
                    BannerRemainingSeconds = 0.9f;
#endif
                    break;

                case RackRushEvent.ShotResolved:
                    ShotResolvedTriggerCount++;
                    LastShotMade = notice.made;
                    LastShotPoints = notice.points;
                    ApplyBallVisual(ToVector3(notice.ballPosition), RackRushPhase.WaitingForBall);
                    LastEventBanner = notice.made ? $"SWISH! +{notice.points} PTS" : "MISS";
                    BannerRemainingSeconds = 1.6f;
                    break;

                case RackRushEvent.BallReady:
                    SetFlightBallVisible(false);
                    if (heldBallVisual != null) heldBallVisual.SetActive(true);
                    break;

                case RackRushEvent.LevelEnded:
                    LastEventBanner = $"Level {Level} Complete";
                    BannerRemainingSeconds = 2.0f;
                    break;

                case RackRushEvent.RunEnded:
                    LastEventBanner = $"Run Ended · {TotalScore} PTS";
                    BannerRemainingSeconds = 3.0f;
                    break;
            }

            return true;
        }

        public void SetInterpolatedBallPosition(Vector3 worldPos)
        {
            if (flightBallTransform != null && flightBallTransform.gameObject.activeSelf)
            {
                flightBallTransform.position = worldPos;
            }
        }

        private void ApplyBallVisual(Vector3 worldPos, RackRushPhase phase)
        {
            bool showFlightBall = phase == RackRushPhase.Flight || phase == RackRushPhase.WaitingForBall;
            SetFlightBallVisible(showFlightBall);
            if (heldBallVisual != null)
            {
                heldBallVisual.SetActive(!showFlightBall);
            }
            if (flightBallTransform != null && showFlightBall)
            {
                flightBallTransform.position = worldPos;
            }
        }

        private void SetFlightBallVisible(bool visible)
        {
            if (flightBallTransform != null)
            {
                flightBallTransform.gameObject.SetActive(visible);
            }
        }

        public static Vector3 ToVector3(CourtPoint p)
        {
            return new Vector3((float)p.x, (float)p.y, (float)p.z);
        }
    }
}
