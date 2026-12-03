using System;

namespace AiBA.Contracts
{
    public enum RackRushInput
    {
        Unspecified, Start, BeginCharge, Release, CancelCharge, Pause, Resume, Retry
    }

    public enum RackRushPhase
    {
        Ready, Charging, Flight, WaitingForBall, BetweenLevels, Finished
    }

    public enum RackRushEvent
    {
        Unspecified, BallReleased, ShotResolved, BallReady, LevelEnded, RunEnded
    }

    [Serializable]
    public struct CourtPoint
    {
        public double x;
        public double y;
        public double z;
    }

    [Serializable]
    public struct RackRushCommand
    {
        public long runId;
        public long sequence;
        public int tick;
        public RackRushInput kind;
    }

    [Serializable]
    public struct RackRushSnapshot
    {
        public long runId;
        public long lastEventSequence;
        public int tick;
        public int remainingTicks;
        public int level;
        public int totalScore;
        public bool paused;
        public bool releasePending;
        public RackRushPhase phase;
        public int shotId;
        public CourtPoint ballPosition;
    }

    [Serializable]
    public struct RackRushNotice
    {
        public long runId;
        public long sequence;
        public int tick;
        public RackRushEvent kind;
        public int shotId;
        public CourtPoint ballPosition;
        public bool made;
        public int points;
    }
}
