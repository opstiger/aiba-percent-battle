namespace AiBA.Gameplay
{
    /// <summary>Engine-independent boundary between Last Shot rules and the Unity input driver.</summary>
    public interface ILastShotLiveController
    {
        bool IsActive { get; }
        bool IsFinished { get; }
        bool IsWinner { get; }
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
        void OnChargePressed();
        void OnChargeReleased();
        void OnChargeCancelled();
    }
}
