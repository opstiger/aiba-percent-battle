using System;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// UNI-03 sample-backed interactive Rack Rush session controller.
    /// Consumes RackRushCommandAdapter commands and drives RackRushScenePresenter with
    /// real CTR-01 flight trajectory, 5-ball rack feeding, pause/resume, cancel-charge,
    /// mid-run quit, consecutive retries, and result summary until INT-01 swaps in Gameplay core.
    /// </summary>
    public sealed class RackRushSampleSessionDriver : MonoBehaviour
    {
        private const int TicksPerSecond = 60;
        private const int LevelDurationTicks = 1800; // 30.0s
        private const int BallsPerRack = 5;
        private const float BallFeedDelaySeconds = 0.85f;
        private const float ChargeRatePerSecond = 1.15f;

        [SerializeField] private RackRushScenePresenter presenter;
        [SerializeField] private RackRushSampleReplayer sampleReplayer;
        [SerializeField] private RackRushCommandAdapter commandAdapter;

        public bool InteractiveModeActive { get; private set; }
        public bool IsInMenu { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsResultVisible { get; private set; }

        public float Charge01 { get; private set; }
        public int BallsRemainingInRack { get; private set; } = BallsPerRack;
        public int ShotsAttempted { get; private set; }
        public int ShotsMade { get; private set; }
        public float FeedRemainingSeconds { get; private set; }
        public string StatusMessage { get; private set; } = "Sample Replay Active";

        private int simTick;
        private int remainingTicks = LevelDurationTicks;
        private int totalScore;
        private int shotIdCounter;
        private long noticeSequence;
        private RackRushPhase phase = RackRushPhase.Ready;

        private bool flightActive;
        private float flightElapsedTicks;
        private float flightDurationTicks = 78f; // tick 30 -> 108 in CTR-01 sample
        private float simTickAccumulator;

        public int RemainingTicks => remainingTicks;
        public float AccuracyPercent => ShotsAttempted > 0 ? (ShotsMade * 100f) / ShotsAttempted : 0f;

        private void Awake()
        {
            if (presenter == null) presenter = GetComponent<RackRushScenePresenter>();
            if (sampleReplayer == null) sampleReplayer = GetComponent<RackRushSampleReplayer>();
            if (commandAdapter == null) commandAdapter = GetComponent<RackRushCommandAdapter>();
        }

        private void OnEnable()
        {
            if (commandAdapter != null)
            {
                commandAdapter.CommandEmitted += HandleCommand;
            }
        }

        private void OnDisable()
        {
            if (commandAdapter != null)
            {
                commandAdapter.CommandEmitted -= HandleCommand;
            }
        }

        public void BindComponents(RackRushScenePresenter p, RackRushSampleReplayer r, RackRushCommandAdapter a)
        {
            if (commandAdapter != null) commandAdapter.CommandEmitted -= HandleCommand;
            presenter = p;
            sampleReplayer = r;
            commandAdapter = a;
            if (commandAdapter != null) commandAdapter.CommandEmitted += HandleCommand;
        }

        private void Update()
        {
            if (!InteractiveModeActive) return;
            StepSimulation(Time.deltaTime);
        }

        public void StartInteractiveRun()
        {
            if (commandAdapter == null) return;
            long nextId = Math.Max(presenter != null ? presenter.ActiveRunId + 1 : 1, commandAdapter.CurrentRunId + 1);
            commandAdapter.RequestStart(nextId);
        }

        public void RetryInteractiveRun()
        {
            if (commandAdapter == null) return;
            long nextId = Math.Max(presenter != null ? presenter.ActiveRunId + 1 : 1, commandAdapter.CurrentRunId + 1);
            commandAdapter.RequestRetry(nextId);
        }

        public void QuitToMenu()
        {
            if (commandAdapter != null && commandAdapter.IsHoldingCharge)
            {
                commandAdapter.RequestCancelCharge();
            }
            InteractiveModeActive = false;
            IsInMenu = true;
            IsPaused = false;
            IsResultVisible = false;
            flightActive = false;
            Charge01 = 0f;
            FeedRemainingSeconds = 0f;
            StatusMessage = "Returned to Menu";
            if (commandAdapter != null) commandAdapter.SyncClockTick(simTick, false, false);
            if (presenter != null && presenter.FlightBallTransform != null)
            {
                presenter.FlightBallTransform.gameObject.SetActive(false);
            }
        }

        public void HandleCommand(RackRushCommand cmd)
        {
            if (presenter == null) return;

            switch (cmd.kind)
            {
                case RackRushInput.Start:
                case RackRushInput.Retry:
                    BeginFreshRun(cmd.runId, cmd.kind == RackRushInput.Retry ? "New Run Started (Clean Reset)" : "Rack Rush L1 Started");
                    break;

                case RackRushInput.BeginCharge:
                    if (!InteractiveModeActive || IsPaused || phase != RackRushPhase.Ready) return;
                    phase = RackRushPhase.Charging;
                    Charge01 = 0f;
                    StatusMessage = "Charging... Release in Green Zone";
                    PublishSnapshot(HoldPoint());
                    break;

                case RackRushInput.CancelCharge:
                    if (!InteractiveModeActive || phase != RackRushPhase.Charging) return;
                    phase = RackRushPhase.Ready;
                    Charge01 = 0f;
                    StatusMessage = "Charge Canceled (Ball Saved)";
                    PublishSnapshot(HoldPoint());
                    break;

                case RackRushInput.Release:
                    if (!InteractiveModeActive || IsPaused || phase != RackRushPhase.Charging) return;
                    LaunchSampleShot();
                    break;

                case RackRushInput.Pause:
                    if (!InteractiveModeActive || IsPaused) return;
                    IsPaused = true;
                    StatusMessage = "Paused";
                    PublishSnapshot(CurrentBallPoint());
                    break;

                case RackRushInput.Resume:
                    if (!InteractiveModeActive || !IsPaused) return;
                    IsPaused = false;
                    StatusMessage = "Resumed";
                    PublishSnapshot(CurrentBallPoint());
                    break;
            }

            if (commandAdapter != null)
            {
                commandAdapter.SyncClockTick(simTick, InteractiveModeActive && !IsResultVisible, IsPaused);
            }
        }

        public void StepSimulation(float dtSeconds)
        {
            if (!InteractiveModeActive || IsPaused || IsResultVisible || dtSeconds <= 0f) return;

            simTickAccumulator += dtSeconds * TicksPerSecond;
            int deltaTicks = Mathf.FloorToInt(simTickAccumulator);
            if (deltaTicks > 0)
            {
                simTickAccumulator -= deltaTicks;
                simTick += deltaTicks;
                remainingTicks = Mathf.Max(0, remainingTicks - deltaTicks);
            }

            if (phase == RackRushPhase.Charging)
            {
                Charge01 = Mathf.PingPong(Charge01 + dtSeconds * ChargeRatePerSecond, 1f);
            }
            else if (phase == RackRushPhase.Flight && flightActive)
            {
                flightElapsedTicks += dtSeconds * TicksPerSecond;
                float u = Mathf.Clamp01(flightElapsedTicks / flightDurationTicks);
                CourtPoint p = EvaluateSampleArc(u);
                if (deltaTicks > 0) PublishSnapshot(p);
                presenter.SetInterpolatedBallPosition(RackRushScenePresenter.ToVector3(p));

                if (flightElapsedTicks >= flightDurationTicks)
                {
                    ResolveActiveShot();
                }
            }
            else if (phase == RackRushPhase.WaitingForBall)
            {
                FeedRemainingSeconds = Mathf.Max(0f, FeedRemainingSeconds - dtSeconds);
                if (FeedRemainingSeconds <= 0f)
                {
                    if (remainingTicks <= 0)
                    {
                        FinishRun();
                    }
                    else
                    {
                        if (BallsRemainingInRack <= 0) BallsRemainingInRack = BallsPerRack;
                        phase = RackRushPhase.Ready;
                        StatusMessage = "Next Ball Ready";
                        PublishNotice(RackRushEvent.BallReady, HoldPoint(), false, 0);
                        PublishSnapshot(HoldPoint());
                    }
                }
            }

            if (remainingTicks <= 0 && phase != RackRushPhase.Flight && phase != RackRushPhase.Finished)
            {
                FinishRun();
            }

            if (commandAdapter != null)
            {
                commandAdapter.SyncClockTick(simTick, InteractiveModeActive && !IsResultVisible, IsPaused);
            }
        }

        private void BeginFreshRun(long runId, string message)
        {
            if (sampleReplayer != null && sampleReplayer.LoadedSample == null)
            {
                sampleReplayer.LoadDefaultSample();
            }

            InteractiveModeActive = true;
            IsInMenu = false;
            IsPaused = false;
            IsResultVisible = false;

            simTick = 0;
            simTickAccumulator = 0f;
            remainingTicks = LevelDurationTicks;
            totalScore = 0;
            shotIdCounter = 0;
            noticeSequence = 0;
            BallsRemainingInRack = BallsPerRack;
            ShotsAttempted = 0;
            ShotsMade = 0;
            Charge01 = 0f;
            FeedRemainingSeconds = 0f;
            flightActive = false;
            phase = RackRushPhase.Ready;
            StatusMessage = message;

            presenter.BeginRun(runId, TicksPerSecond);
            PublishSnapshot(HoldPoint());
        }

        private void LaunchSampleShot()
        {
            shotIdCounter++;
            ShotsAttempted++;
            BallsRemainingInRack = Mathf.Max(0, BallsRemainingInRack - 1);
            phase = RackRushPhase.Flight;
            flightActive = true;
            flightElapsedTicks = 0f;
            StatusMessage = $"Shot #{shotIdCounter} In Flight";

            CourtPoint start = HoldPoint();
            PublishNotice(RackRushEvent.BallReleased, start, false, 0);
            PublishSnapshot(start);
        }

        private void ResolveActiveShot()
        {
            flightActive = false;
            bool isMoneyBall = BallsRemainingInRack == 0;
            bool made = true; // Sample-backed interactive loop uses CTR-01 swish arc
            int pts = isMoneyBall ? 3 : 2;
            if (made)
            {
                ShotsMade++;
                totalScore += pts;
            }

            phase = RackRushPhase.WaitingForBall;
            FeedRemainingSeconds = BallFeedDelaySeconds;
            Charge01 = 0f;
            StatusMessage = $"Swish +{pts} · Feeding Next Ball...";

            CourtPoint endPt = EndPoint();
            PublishNotice(RackRushEvent.ShotResolved, endPt, made, pts);
            PublishSnapshot(endPt);
        }

        private void FinishRun()
        {
            phase = RackRushPhase.Finished;
            IsResultVisible = true;
            flightActive = false;
            Charge01 = 0f;
            StatusMessage = $"Run Complete · {totalScore} PTS";
            PublishNotice(RackRushEvent.RunEnded, CurrentBallPoint(), false, 0);
            PublishSnapshot(CurrentBallPoint());
            if (commandAdapter != null) commandAdapter.SyncClockTick(simTick, false, false);
        }

        private void PublishSnapshot(CourtPoint ballPos)
        {
            simTick = Mathf.Max(simTick, presenter.LastAppliedSnapshotTick + 1);
            presenter.TryApplySnapshot(new RackRushSnapshot
            {
                runId = presenter.ActiveRunId,
                lastEventSequence = noticeSequence,
                tick = simTick,
                remainingTicks = remainingTicks,
                level = 1,
                totalScore = totalScore,
                paused = IsPaused,
                phase = phase,
                shotId = shotIdCounter,
                ballPosition = ballPos
            });
        }

        private void PublishNotice(RackRushEvent kind, CourtPoint ballPos, bool made, int points)
        {
            noticeSequence++;
            presenter.TryApplyNotice(new RackRushNotice
            {
                runId = presenter.ActiveRunId,
                sequence = noticeSequence,
                tick = simTick,
                kind = kind,
                shotId = shotIdCounter,
                ballPosition = ballPos,
                made = made,
                points = points
            });
        }

        private CourtPoint HoldPoint() => new CourtPoint { x = 0.0, y = 2.60, z = -0.96 };
        private CourtPoint EndPoint() => new CourtPoint { x = 0.0, y = 2.5813, z = -8.1084 };

        private CourtPoint CurrentBallPoint()
        {
            if (presenter != null && presenter.HasSnapshot) return presenter.CurrentSnapshot.ballPosition;
            return HoldPoint();
        }

        private CourtPoint EvaluateSampleArc(float u)
        {
            var sample = sampleReplayer != null ? sampleReplayer.LoadedSample : null;
            if (sample != null && sample.snapshots != null && sample.snapshots.Length >= 7)
            {
                // Snapshots [2..6] span ticks 30..108
                float targetTick = Mathf.Lerp(30f, 108f, u);
                for (int i = 2; i < sample.snapshots.Length - 1; i++)
                {
                    var a = sample.snapshots[i];
                    var b = sample.snapshots[i + 1];
                    if (targetTick <= b.tick || i == sample.snapshots.Length - 2)
                    {
                        float t = b.tick > a.tick ? Mathf.Clamp01((targetTick - a.tick) / (float)(b.tick - a.tick)) : 1f;
                        return new CourtPoint
                        {
                            x = Mathf.Lerp((float)a.ballPosition.x, (float)b.ballPosition.x, t),
                            y = Mathf.Lerp((float)a.ballPosition.y, (float)b.ballPosition.y, t),
                            z = Mathf.Lerp((float)a.ballPosition.z, (float)b.ballPosition.z, t)
                        };
                    }
                }
            }
            // Fallback smooth arc
            float y = Mathf.Lerp(2.60f, 2.58f, u) + Mathf.Sin(u * Mathf.PI) * 2.15f;
            float z = Mathf.Lerp(-0.96f, -8.11f, u);
            return new CourtPoint { x = 0.0, y = y, z = z };
        }
    }
}
