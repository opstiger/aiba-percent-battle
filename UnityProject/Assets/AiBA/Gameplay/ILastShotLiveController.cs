namespace AiBA.Gameplay
{
    /// <summary>One fresh camera-derived sample used by the controllable off-ball challenge.</summary>
    public readonly struct LastShotOffBallSample
    {
        public readonly double ShoulderCenterX;
        public readonly bool HandsRaised;
        public readonly bool CanReadHands;
        public readonly bool IsValid;

        public LastShotOffBallSample(double shoulderCenterX, bool handsRaised, bool canReadHands, bool isValid = true)
        {
            ShoulderCenterX = shoulderCenterX;
            HandsRaised = handsRaised;
            CanReadHands = canReadHands;
            IsValid = isValid;
        }
    }

    /// <summary>Engine-independent boundary between Last Shot rules and the Unity input driver.</summary>
    public interface ILastShotLiveController
    {
        bool IsActive { get; }
        bool IsFinished { get; }
        bool IsWinner { get; }
        bool PassWasIntercepted { get; }
        bool IsWaitingForPass { get; }
        bool HasShotReplay { get; }
        double PlayerCourtX { get; }
        bool IsCharging { get; }
        int ChallengeIndex { get; }
        int HomeScore { get; }
        int AwayScore { get; }
        double RemainingClockSeconds { get; }
        double Power { get; }
        LastShotPhase Phase { get; }
        LastShotSession Session { get; }
        string ActiveChallengeTitle { get; }

        bool BeginDailyChallenge();
        void BeginPractice(int index = -1);
        void SelectNextChallenge();
        void StopAndClear();
        void SetPaused(bool value);
        bool ReplayLastShot();
        void OnChargePressed();
        void OnChargeReleased();
        void OnChargeCancelled();
        void ApplyOffBallSample(LastShotOffBallSample sample, double sampleTime);
    }
}
