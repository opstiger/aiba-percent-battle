using System;
using System.Collections.Generic;
using AiBA.Contracts;
using AiBA.Gameplay;

namespace AiBA.Bootstrap
{
    /// <summary>One Classic Rack Rush match and its fixed-step clock for a scene controller.</summary>
    public sealed class RackRushSession
    {
        private const double TickRoundingTolerance = 1e-9;
        private readonly RackRushShotSettings settings;
        private readonly ShotDifficulty difficulty;
        private readonly uint seed;
        private ClassicRackRush match;
        private double pendingTicks;
        private bool active;

        public RackRushSession(RackRushShotSettings settings, ShotDifficulty difficulty, uint seed, GameModeKind mode = GameModeKind.RackRushClassic)
        {
            this.settings = settings;
            this.difficulty = difficulty;
            this.seed = seed;
            match = new ClassicRackRush(settings, difficulty, seed, mode);
        }

        public void SetMode(GameModeKind mode)
        {
            if (match.Mode == mode) return;
            active = false;
            pendingTicks = 0;
            var physics = match.PhysicsProfile;
            match = new ClassicRackRush(settings, difficulty, seed, mode);
            match.SetPhysicsProfile(physics);
        }

        public event Action<RackRushSnapshot> SnapshotPublished;
        public event Action<RackRushNotice> NoticePublished;

        public GameModeKind Mode => match.Mode;
        public int ElapsedTicks => match.ElapsedTicks;
        public int ActiveSpotIndex => match.ActiveSpotIndex;
        public string ActiveSpotLabel => match.ActiveSpotLabel;
        public int ContestMoneyRackIndex => match.ContestMoneyRackIndex;
        public bool IsContestDeepShot => match.IsContestDeepShot;
        public bool IsContestTieBreak => match.IsContestTieBreak;
        public int ContestAttemptLimit => match.ContestAttemptLimit;
        public double ShotIdealPower => match.ShotIdealPower;
        public double ShotSweetZone => match.ShotSweetZone;
        public CourtPoint CurrentShooterOrigin => match.CurrentShooterOrigin;
        public PanoramicArcController Panoramic => match.Panoramic;
        public VenuePhysicsProfile PhysicsProfile => match.PhysicsProfile;
        public void SetPhysicsProfile(VenuePhysicsProfile profile) => match.SetPhysicsProfile(profile);
        public void ConfigureContestTieBreak(bool enabled, int deepSpotIndex = 5) => match.ConfigureContestTieBreak(enabled, deepSpotIndex);
        public int ActiveBattleSpotPoints => match.ActiveBattleSpotPoints;
        public int OpponentScore => match.OpponentScore;
        public int OpponentSpotIndex => match.OpponentSpotIndex;
        public bool SuperChanceOpen => match.SuperChanceOpen;
        public int SuperStreak => match.SuperStreak;
        public int CurrentStreak => match.CurrentStreak;
        public int BestStreak => match.BestStreak;
        public void SetPracticeSpot(int spotIndex) => match.SetPracticeSpot(spotIndex);
        public bool TrySetBattleSpot(int spotIndex) => match.TrySetBattleSpot(spotIndex);
        public bool TryJumpToSuperSpot() => match.TryJumpToSuperSpot();

        public RackRushSnapshot Current => match.Snapshot();
        public bool AcceptsInput => active && !match.IsFinished;
        public bool CanShoot => AcceptsInput && match.CanShoot;
        public bool HasHeldBall => active && match.HasHeldBall;
        public bool ReleasePending => active && match.ReleasePending;
        public bool IsMoneyBallInHand => active && match.IsMoneyBallInHand;
        public bool BallInFlight => active && match.BallInFlight;
        public double Charge01 => active ? match.Power / 100 : 0;
        public bool PowerMeterVisible => active && match.PowerMeterVisible;
        public int RackStock => match.RackStock;
        public int Attempts => match.Attempts;
        public int Makes => match.Makes;
        public int LevelScore => match.LevelScore;
        public int LevelTarget => match.LevelTarget;
        public bool Completed => match.Completed;
        public IReadOnlyList<RackRushLevelResult> LevelResults => match.LevelResults;

        public bool TryGetRefill(out RackRushRefillState refill)
        {
            if (active) return match.TryGetRefill(out refill);
            refill = default;
            return false;
        }

        public void CopyFlightPoses(List<RackRushFlightPose> destination)
        {
            if (active) match.CopyFlightPoses(destination);
            else destination.Clear();
        }

        public bool TryApply(RackRushCommand command)
        {
            var opensRun = command.kind == RackRushInput.Start || command.kind == RackRushInput.Retry;
            if ((!opensRun && !active) || !match.TryApply(command)) return false;
            if (opensRun)
            {
                pendingTicks = 0;
                active = true;
                Publish();
            }
            return true;
        }

        public void Advance(double elapsedSeconds)
        {
            if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            if (!AcceptsInput) return;

            pendingTicks += elapsedSeconds * ClassicRackRush.TicksPerSecond;
            while (AcceptsInput && pendingTicks + TickRoundingTolerance >= 1)
            {
                pendingTicks = Math.Max(0, pendingTicks - 1);
                match.Advance();
                Publish();
            }
        }

        public void Leave()
        {
            active = false;
            pendingTicks = 0;
        }

        private void Publish()
        {
            SnapshotPublished?.Invoke(match.Snapshot());
            foreach (var notice in match.Notices) NoticePublished?.Invoke(notice);
            match.ClearNotices();
        }
    }
}
