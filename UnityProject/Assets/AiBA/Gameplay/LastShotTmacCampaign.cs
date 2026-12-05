using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum TmacCampaignPhase
    {
        Idle,
        LivePlay,
        CatchAndShoot,
        BallInFlight,
        Interlude,
        FoulCall,
        FreeThrowIntro,
        FreeThrowReady,
        Won,
        Missed,
        TimedOut
    }

    public readonly struct TmacStageDefinition
    {
        public readonly double ClockStart;
        public readonly double LiveSeconds;
        public readonly double CutSeconds;
        public readonly CourtPoint CutStart;
        public readonly int HomePoints;
        public readonly bool SelfDribble;
        public readonly bool AndOne;
        public readonly CourtPoint ShotOrigin;
        public readonly double InterludeSeconds;
        public readonly double ClockAfterInterlude;
        public readonly int AwayInterludePoints;
        public readonly string InterludeType;

        public TmacStageDefinition(double clockStart, double liveSeconds, double cutSeconds, CourtPoint cutStart,
            int homePoints, bool selfDribble, bool andOne, CourtPoint shotOrigin, double interludeSeconds,
            double clockAfterInterlude, int awayInterludePoints, string interludeType)
        {
            ClockStart = clockStart;
            LiveSeconds = liveSeconds;
            CutSeconds = cutSeconds;
            CutStart = cutStart;
            HomePoints = homePoints;
            SelfDribble = selfDribble;
            AndOne = andOne;
            ShotOrigin = shotOrigin;
            InterludeSeconds = interludeSeconds;
            ClockAfterInterlude = clockAfterInterlude;
            AwayInterludePoints = awayInterludePoints;
            InterludeType = interludeType;
        }
    }

    /// <summary>
    /// Playable, deterministic four-possession T-Mac story kernel. Each stage preserves the
    /// frozen Web clock, possession window, 3+1 stage, opponent free-throw interludes and steal.
    /// Presentation owns the on-screen choreography and sends charge/release input here.
    /// </summary>
    public sealed class LastShotTmacCampaign
    {
        public static readonly TmacStageDefinition[] Stages =
        {
            new TmacStageDefinition(39.0, 4.8, 2.2, new CourtPoint { x = -4.2, z = -1.775 }, 3, false, false, new CourtPoint { x = 1.1, y = 0, z = -0.475 }, 3.8, 31.0, 2, "foe_ft"),
            new TmacStageDefinition(31.0, 6.7, 2.8, new CourtPoint { x = -2.0, z = 6.225 }, 4, true, true, new CourtPoint { x = -4.9, y = 0, z = -1.875 }, 3.8, 16.0, 2, "foe_ft"),
            new TmacStageDefinition(16.0, 4.8, 2.6, new CourtPoint { x = -1.8, z = 7.225 }, 3, true, false, new CourtPoint { x = -5.3, y = 0, z = -0.675 }, 4.2, 7.5, 0, "steal"),
            new TmacStageDefinition(7.5, 5.8, 2.5, new CourtPoint { x = 5.6, z = 5.725 }, 3, true, false, new CourtPoint { x = 5.5, y = 0, z = -0.875 }, 3.4, 0.0, 0, "buzzer_win")
        };

        public int StageIndex { get; private set; } = -1;
        public int HomeScore { get; private set; }
        public int AwayScore { get; private set; }
        public double ClockSeconds { get; private set; }
        public double StageElapsedSeconds { get; private set; }
        public double Power { get; private set; }
        public TmacCampaignPhase Phase { get; private set; } = TmacCampaignPhase.Idle;
        public TmacStageDefinition CurrentStage => Stages[Math.Max(0, StageIndex)];
        public CourtPoint ShotOrigin => CurrentStage.ShotOrigin;
        public bool IsCutting => Phase == TmacCampaignPhase.LivePlay;
        public bool IsSelfDribbling => IsCutting && CurrentStage.SelfDribble;

        public CourtPoint SamplePlayerPosition()
        {
            if (!IsCutting) return ShotOrigin;

            var start = CurrentStage.CutStart;
            var end = ShotOrigin;
            double progress = StageElapsedSeconds / CurrentStage.CutSeconds;
            double eased = progress * progress * (3 - 2 * progress);
            double dx = end.x - start.x;
            double dz = end.z - start.z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            double sideX = -dz / distance;
            double sideZ = dx / distance;
            double outward = sideX * end.x + sideZ * end.z > 0 ? 1 : -1;
            double arc = Math.Sin(Math.PI * progress) * 0.32 * outward;
            return new CourtPoint
            {
                x = start.x + dx * eased + sideX * arc,
                z = start.z + dz * eased + sideZ * arc,
            };
        }
        public int HomePointsThisStage => StageIndex < 0 ? 0 : CurrentStage.HomePoints;
        public bool IsCharging { get; private set; }
        public bool MadeShot { get; private set; }
        public bool IsFreeThrowReady => Phase == TmacCampaignPhase.FreeThrowReady;
        public bool IsFreeThrowInFlight { get; private set; }
        public int FreeThrowsMade { get; private set; }
        public int TotalHomePoints => HomeScore - 68;
        public BallFlight ShotFlight { get; private set; }
        public LastShotContestResult ContestResult { get; private set; }
        public double ShotFlightElapsedSeconds { get; private set; }

        private const double ChargeRate = 95.0;
        private const double IdealPower = 74.0;
        private const double MakeWindow = 7.5;
        private double flightRemaining;
        private double interludeRemaining;
        private double foulCallRemaining;
        private double freeThrowIntroRemaining;
        private int shotSequence;
        private readonly IndoorShotLauncher shotLauncher = new IndoorShotLauncher();

        public void Start()
        {
            StageIndex = 0;
            HomeScore = 68;
            AwayScore = 76;
            ClockSeconds = Stages[0].ClockStart;
            StageElapsedSeconds = 0.0;
            Power = 0.0;
            MadeShot = false;
            IsFreeThrowInFlight = false;
            FreeThrowsMade = 0;
            ShotFlight = null;
            ContestResult = LastShotContestResult.None;
            ShotFlightElapsedSeconds = 0.0;
            IsCharging = false;
            Phase = TmacCampaignPhase.LivePlay;
        }

        public bool BeginCharge()
        {
            if ((Phase != TmacCampaignPhase.CatchAndShoot && Phase != TmacCampaignPhase.FreeThrowReady) ||
                IsCharging || (Phase != TmacCampaignPhase.FreeThrowReady && ClockSeconds <= 0.0)) return false;
            IsCharging = true;
            Power = 0.0;
            return true;
        }

        public bool ReleaseShot(double contestStrength = 0.0, double contestRoll = 1.0)
        {
            if ((Phase != TmacCampaignPhase.CatchAndShoot && Phase != TmacCampaignPhase.FreeThrowReady) || !IsCharging) return false;
            IsCharging = false;
            IsFreeThrowInFlight = Phase == TmacCampaignPhase.FreeThrowReady;
            if (!IsFreeThrowInFlight && ClockSeconds <= 0.0)
            {
                Phase = TmacCampaignPhase.TimedOut;
                return false;
            }
            var origin = IsFreeThrowInFlight
                ? LastShotSession.FreeThrowOrigin
                : new CourtPoint { x = ShotOrigin.x, y = 2.52, z = ShotOrigin.z };
            var error = (Power - IdealPower) / MakeWindow;
            var lateral = ((shotSequence * 37) % 17 - 8) * 0.0015;
            var noise = ((shotSequence * 19) % 13 - 6) * 0.012;
            var luck = ((shotSequence++ * 618033 + 271828) % 1000) / 1000.0;
            var launch = shotLauncher.Launch(origin, ThreePointSpots.FlightSecondsFor(origin), error, lateral, noise, luck,
                ShotDifficulty.Normal, new ShotMeter(Power, IdealPower));
            ShotFlight = IndoorBallFlight.Simulate(origin, launch.Velocity, launch.Spin);
            ContestResult = LastShotContestResult.None;
            if (!IsFreeThrowInFlight && !(CurrentStage.AndOne && ShotFlight.Made))
            {
                ShotFlight = LastShotContest.Resolve(ShotFlight, launch, origin, contestStrength, contestRoll, out var contest);
                ContestResult = contest;
            }
            ShotFlightElapsedSeconds = 0.0;
            MadeShot = ShotFlight.Made;
            // Every story shot is a three; stage 2's scripted and-one adds the fourth point.
            flightRemaining = ShotFlight.Duration;
            Phase = TmacCampaignPhase.BallInFlight;
            return true;
        }

        public void CancelCharge()
        {
            if (!IsCharging) return;
            IsCharging = false;
            Power = 0.0;
        }

        public void Advance(double dtSeconds)
        {
            if (dtSeconds <= 0.0 || Phase == TmacCampaignPhase.Idle || Phase == TmacCampaignPhase.Won ||
                Phase == TmacCampaignPhase.Missed || Phase == TmacCampaignPhase.TimedOut) return;

            if (Phase == TmacCampaignPhase.FoulCall)
            {
                foulCallRemaining -= dtSeconds;
                if (foulCallRemaining <= 0.0)
                {
                    freeThrowIntroRemaining = 1.15;
                    Phase = TmacCampaignPhase.FreeThrowIntro;
                }
                return;
            }
            if (Phase == TmacCampaignPhase.FreeThrowIntro)
            {
                freeThrowIntroRemaining -= dtSeconds;
                if (freeThrowIntroRemaining <= 0.0) Phase = TmacCampaignPhase.FreeThrowReady;
                return;
            }
            if (Phase == TmacCampaignPhase.Interlude)
            {
                interludeRemaining -= dtSeconds;
                if (interludeRemaining <= 0.0) BeginNextStage();
                return;
            }
            if (Phase == TmacCampaignPhase.FreeThrowReady)
            {
                if (IsCharging) Power = Math.Min(100.0, Power + ChargeRate * dtSeconds);
                return;
            }
            if (Phase == TmacCampaignPhase.BallInFlight && IsFreeThrowInFlight)
            {
                ShotFlightElapsedSeconds += dtSeconds;
                flightRemaining -= dtSeconds;
                if (flightRemaining <= 0.0)
                {
                    IsFreeThrowInFlight = false;
                    if (MadeShot)
                    {
                        HomeScore += 1;
                        FreeThrowsMade++;
                        BeginInterlude();
                    }
                    else Phase = TmacCampaignPhase.Missed;
                }
                return;
            }

            StageElapsedSeconds += dtSeconds;
            ClockSeconds = Math.Max(0.0, ClockSeconds - dtSeconds);
            if (Phase == TmacCampaignPhase.LivePlay && StageElapsedSeconds >= CurrentStage.CutSeconds)
                Phase = TmacCampaignPhase.CatchAndShoot;

            if (Phase == TmacCampaignPhase.CatchAndShoot)
            {
                if (IsCharging) Power = Math.Min(100.0, Power + ChargeRate * dtSeconds);
                if (ClockSeconds <= 0.0 || StageElapsedSeconds >= CurrentStage.LiveSeconds)
                {
                    IsCharging = false;
                    Phase = TmacCampaignPhase.TimedOut;
                }
            }
            else if (Phase == TmacCampaignPhase.BallInFlight)
            {
                ShotFlightElapsedSeconds += dtSeconds;
                flightRemaining -= dtSeconds;
                if (flightRemaining <= 0.0)
                {
                    if (!MadeShot)
                    {
                        Phase = TmacCampaignPhase.Missed;
                        return;
                    }

                    HomeScore += CurrentStage.AndOne ? CurrentStage.HomePoints - 1 : CurrentStage.HomePoints;
                    if (CurrentStage.AndOne)
                    {
                        foulCallRemaining = 2.8;
                        Phase = TmacCampaignPhase.FoulCall;
                        return;
                    }
                    if (StageIndex == Stages.Length - 1)
                    {
                        Phase = HomeScore > AwayScore ? TmacCampaignPhase.Won : TmacCampaignPhase.Missed;
                        return;
                    }
                    BeginInterlude();
                }
            }
        }

        private void BeginInterlude()
        {
            var completed = CurrentStage;
            AwayScore += completed.AwayInterludePoints;
            interludeRemaining = completed.InterludeSeconds;
            Phase = TmacCampaignPhase.Interlude;
        }

        private void BeginNextStage()
        {
            var completedStage = Stages[StageIndex];
            StageIndex++;
            if (StageIndex >= Stages.Length)
            {
                Phase = HomeScore > AwayScore ? TmacCampaignPhase.Won : TmacCampaignPhase.Missed;
                return;
            }
            ClockSeconds = completedStage.ClockAfterInterlude;
            StageElapsedSeconds = 0.0;
            Power = 0.0;
            MadeShot = false;
            IsFreeThrowInFlight = false;
            ShotFlight = null;
            ContestResult = LastShotContestResult.None;
            ShotFlightElapsedSeconds = 0.0;
            IsCharging = false;
            Phase = TmacCampaignPhase.LivePlay;
        }
    }
}
