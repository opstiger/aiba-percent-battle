using System;
using System.Collections.Generic;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum LastShotPhase
    {
        Idle = 0,
        LivePlay = 1,
        CatchAndShoot = 2,
        BallInFlight = 3,
        GameWinner = 4,
        MissedShot = 5,
        BuzzerExpired = 6,
        Interlude = 7,
        PassInFlight = 8,
        Overtime = 9,
        FoulCall = 10,
        FreeThrowReady = 11,
        FreeThrowPause = 12
    }

    public readonly struct LastShotWaypoint
    {
        public readonly double Time;
        public readonly double X;
        public readonly double Z;

        public LastShotWaypoint(double t, double x, double z)
        {
            Time = t;
            X = x;
            Z = z;
        }
    }

    public sealed class LastShotActorTrack
    {
        public readonly string Id;
        public readonly string Role;
        public readonly bool IsAlly;
        public readonly double HeightScale;
        public readonly LastShotWaypoint[] Path;
        public readonly string MarksActorId;
        public readonly bool IsHelpDefender;
        public readonly double MarkGapMeters;

        public LastShotActorTrack(string id, string role, bool isAlly, double heightScale, LastShotWaypoint[] path,
            string marksActorId = null, bool isHelpDefender = false, double markGapMeters = 1.15)
        {
            Id = id;
            Role = role;
            IsAlly = isAlly;
            HeightScale = heightScale;
            Path = path;
            MarksActorId = marksActorId ?? DefaultMarkFor(id);
            IsHelpDefender = isHelpDefender || id == "foe2";
            MarkGapMeters = markGapMeters;
        }

        private static string DefaultMarkFor(string actorId)
        {
            switch (actorId)
            {
                case "foe1": return "ally0";
                case "foe3": return "ally1";
                case "foe4": return "ally3";
                default: return null;
            }
        }

        public CourtPoint SamplePosition(double t)
        {
            if (Path == null || Path.Length == 0) return default;
            if (t <= Path[0].Time) return new CourtPoint { x = Path[0].X, y = 0, z = Path[0].Z };
            for (int i = 0; i < Path.Length - 1; i++)
            {
                var a = Path[i];
                var b = Path[i + 1];
                if (t <= b.Time)
                {
                    double span = Math.Max(1e-6, b.Time - a.Time);
                    double u = (t - a.Time) / span;
                    // Match src/modes/last-shot/squad.js:samplePath exactly. The web actors
                    // ease out of and into each authored waypoint instead of moving at a
                    // constant speed through sharp direction changes.
                    double eased = u * u * (3.0 - 2.0 * u);
                    return new CourtPoint
                    {
                        x = a.X + (b.X - a.X) * eased,
                        y = 0,
                        z = a.Z + (b.Z - a.Z) * eased
                    };
                }
            }
            var last = Path[Path.Length - 1];
            return new CourtPoint { x = last.X, y = 0, z = last.Z };
        }
    }

    /// <summary>Ports the web Last Shot squad's two-pass player/actor spacing relaxation.</summary>
    public static class LastShotActorSpacing
    {
        public const double MinimumActorGapMeters = 0.98;
        public const double MinimumPlayerGapMeters = 1.15;

        public static void Separate(LastShotActorTrack[] actors,
            Dictionary<string, CourtPoint> positions, CourtPoint playerPosition)
        {
            if (actors == null || positions == null) return;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < actors.Length; i++)
                {
                    var first = actors[i];
                    if (!positions.TryGetValue(first.Id, out var a)) continue;
                    for (int j = i + 1; j < actors.Length; j++)
                    {
                        var second = actors[j];
                        if (!positions.TryGetValue(second.Id, out var b)) continue;
                        double dx = b.x - a.x;
                        double dz = b.z - a.z;
                        double distance = Math.Sqrt(dx * dx + dz * dz);
                        if (distance >= MinimumActorGapMeters) continue;
                        if (distance < 1e-4)
                        {
                            dx = Math.Cos(i * 2.4);
                            dz = Math.Sin(i * 2.4);
                            double halfGap = MinimumActorGapMeters * 0.5;
                            a.x -= dx * halfGap;
                            a.z -= dz * halfGap;
                            b.x += dx * halfGap;
                            b.z += dz * halfGap;
                            positions[first.Id] = a;
                            positions[second.Id] = b;
                            continue;
                        }
                        double push = (MinimumActorGapMeters - distance) / distance * 0.5;
                        a.x -= dx * push;
                        a.z -= dz * push;
                        b.x += dx * push;
                        b.z += dz * push;
                        positions[first.Id] = a;
                        positions[second.Id] = b;
                    }
                }

                foreach (var actor in actors)
                {
                    if (!positions.TryGetValue(actor.Id, out var position)) continue;
                    double dx = position.x - playerPosition.x;
                    double dz = position.z - playerPosition.z;
                    double distance = Math.Sqrt(dx * dx + dz * dz);
                    if (distance >= MinimumPlayerGapMeters) continue;
                    if (distance < 1e-4)
                    {
                        position.x += MinimumPlayerGapMeters;
                        positions[actor.Id] = position;
                        continue;
                    }
                    double push = (MinimumPlayerGapMeters - distance) / distance;
                    position.x += dx * push;
                    position.z += dz * push;
                    positions[actor.Id] = position;
                }
            }
        }
    }

    public sealed class LastShotChallengeConfig
    {
        public readonly string ChallengeId;
        public readonly string Title;
        public readonly string Subtitle;
        public readonly int ScoreHome;
        public readonly int ScoreAway;
        public readonly double GameClockSeconds;
        public readonly double PassAtSeconds;
        public readonly int ShotSpotIndex;
        public readonly CourtPoint ShotOrigin;
        public readonly LastShotActorTrack[] Actors;

        public LastShotChallengeConfig(
            string id, string title, string subtitle,
            int home, int away, double gameClock, double passAt,
            int spotIndex, LastShotActorTrack[] actors)
            : this(id, title, subtitle, home, away, gameClock, passAt, spotIndex,
                ThreePointSpots.Get(spotIndex).Origin, actors)
        {
        }

        public LastShotChallengeConfig(
            string id, string title, string subtitle,
            int home, int away, double gameClock, double passAt,
            int spotIndex, CourtPoint shotOrigin, LastShotActorTrack[] actors)
        {
            ChallengeId = id;
            Title = title;
            Subtitle = subtitle;
            ScoreHome = home;
            ScoreAway = away;
            GameClockSeconds = gameClock;
            PassAtSeconds = passAt;
            ShotSpotIndex = spotIndex;
            ShotOrigin = shotOrigin;
            Actors = actors;
        }
    }

    /// <summary>
    /// Last Shot challenge turn state. The scenario source data is ported from frozen Web v2.49.16;
    /// scene, HUD and input integration are handled by the presentation/bootstrap layer.
    /// </summary>
    public sealed class LastShotSession
    {
        public static readonly LastShotChallengeConfig Finals98 = new LastShotChallengeConfig(
            "ls-tribute-finals", "THE LAST SHOT", "总决赛 · 第四节最后 7 秒",
            85, 86, 7.0, 4.6, 3, LastShotChoreographyData.For("ls-tribute-finals"));

        public static readonly LastShotChallengeConfig GameSeven = new LastShotChallengeConfig(
            "ls-game-seven", "GAME SEVEN", "抢七 · 第四节最后 6 秒",
            98, 100, 6.4, 4.2, 2, LastShotChoreographyData.For("ls-game-seven"));

        public static readonly LastShotChallengeConfig CornerBuried = new LastShotChallengeConfig(
            "ls-corner-buried", "CORNER BURIED", "客场 · 平局 · 最后 5 秒",
            104, 104, 5.4, 3.6, 0, LastShotChoreographyData.For("ls-corner-buried"));

        public static readonly LastShotChallengeConfig TMac35s = new LastShotChallengeConfig(
            "ls-tmac-35s", "T-MAC 35s · 13 PTS", "麦迪时刻 · 35 秒 13 分完整剧情",
            68, 76, 39.0, 2.2, 1, new CourtPoint { x = 1.1, y = 0.0, z = -0.475 },
            LastShotChoreographyData.For("ls-tmac-35s"));

        public static readonly LastShotChallengeConfig OffBall12s = new LastShotChallengeConfig(
            "ls-offball", "弱侧的十二秒", "抢七 · 五对五体感实战",
            98, 100, 12.0, 4.2, 2, LastShotChoreographyData.For("ls-offball"));

        public static readonly LastShotChallengeConfig[] AllChallenges =
        {
            Finals98, GameSeven, CornerBuried, TMac35s, OffBall12s
        };

        /// <summary>
        /// Deterministic UTC daily challenge rotation across the 4 primary Last Shot challenges.
        /// </summary>
        public static LastShotChallengeConfig GetDailyChallenge(DateTime utcNow)
        {
            var utcDate = utcNow.Kind == DateTimeKind.Utc ? utcNow.Date : utcNow.ToUniversalTime().Date;
            int dayIndex = (int)(utcDate - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;
            int idx = ((dayIndex % 4) + 4) % 4;
            return AllChallenges[idx];
        }

        public static int TMacStagePoints(int stageIndex) => stageIndex == 1 ? 4 : 3; // Stage 2 is 3+1!
        public static int TMacTotalTargetPoints => 3 + 4 + 3 + 3; // 13 points in 35 seconds!

        public LastShotChallengeConfig Config { get; }
        public LastShotPhase Phase { get; private set; } = LastShotPhase.Idle;
        public double ElapsedSeconds { get; private set; }
        public double RemainingClockSeconds => Math.Max(0.0, Config.GameClockSeconds - ElapsedSeconds);
        public int HomeScore { get; private set; }
        public int AwayScore { get; private set; }
        public bool IsCharging { get; private set; }
        public double Power { get; private set; }
        public double FlightRemainingSeconds { get; private set; }
        public bool ShotReleasedBeforeBuzzer { get; private set; }
        public bool ShotWillMake { get; private set; }
        public bool FieldGoalMade { get; private set; }
        public bool ShootingFoul { get; private set; }
        public bool FoulAndOne { get; private set; }
        public bool IsFreeThrowFlight { get; private set; }
        public int FreeThrowsRemaining { get; private set; }
        public int FreeThrowsMade { get; private set; }
        public int FreeThrowsTaken { get; private set; }
        public bool PassWasIntercepted { get; private set; }
        public LastShotPossessionResult Result { get; private set; }
        public bool IsOffBallChallenge => Config.ChallengeId == OffBall12s.ChallengeId;
        public BallFlight ShotFlight { get; private set; }
        public LastShotContestResult ContestResult { get; private set; }
        public double ShotFlightElapsedSeconds { get; private set; }
        public double PassFlightRemainingSeconds { get; private set; }
        public CourtPoint CurrentShotOrigin => shotOrigin;
        public static CourtPoint FreeThrowOrigin => new CourtPoint { x = 0.0, y = 2.52, z = IndoorBallFlight.RimZ + 4.6 };
        private CourtPoint shotOrigin;
        private readonly IndoorShotLauncher shotLauncher = new IndoorShotLauncher();
        private int shotSequence;

        private readonly double idealPower;
        private readonly double chargeRate;
        private readonly double makeWindow;
        private readonly ShotRandom foulRandom;
        private double foulCallRemainingSeconds;
        private double freeThrowPauseRemainingSeconds;

        public LastShotSession(LastShotChallengeConfig config, double idealPower = 74.0, double chargeRate = 95.0,
            double makeWindow = 7.5, uint foulSeed = 0)
        {
            Config = config ?? Finals98;
            this.idealPower = idealPower;
            this.chargeRate = chargeRate;
            this.makeWindow = makeWindow;
            foulRandom = new ShotRandom(foulSeed == 0 ? unchecked((uint)DateTime.UtcNow.Ticks) : foulSeed);
            HomeScore = Config.ScoreHome;
            AwayScore = Config.ScoreAway;
            shotOrigin = Config.ShotOrigin;
        }

        public void Start()
        {
            Phase = LastShotPhase.LivePlay;
            ElapsedSeconds = 0.0;
            HomeScore = Config.ScoreHome;
            AwayScore = Config.ScoreAway;
            IsCharging = false;
            Power = 0.0;
            FlightRemainingSeconds = 0.0;
            ShotReleasedBeforeBuzzer = false;
            ShotWillMake = false;
            FieldGoalMade = false;
            ShootingFoul = false;
            FoulAndOne = false;
            IsFreeThrowFlight = false;
            FreeThrowsRemaining = 0;
            FreeThrowsMade = 0;
            FreeThrowsTaken = 0;
            foulCallRemainingSeconds = 0.0;
            freeThrowPauseRemainingSeconds = 0.0;
            ShotFlight = null;
            ContestResult = LastShotContestResult.None;
            ShotFlightElapsedSeconds = 0.0;
            PassFlightRemainingSeconds = 0.0;
            shotOrigin = Config.ShotOrigin;
            PassWasIntercepted = false;
            Result = default;
        }

        /// <summary>Resolves the live pass request in the off-ball story; other stories keep authored timing.</summary>
        public bool ReceiveOffBallPass(bool intercepted)
        {
            if (!IsOffBallChallenge || Phase != LastShotPhase.LivePlay || RemainingClockSeconds <= 0.0)
                return false;
            if (intercepted)
            {
                PassWasIntercepted = true;
                Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, false, false, false, 0,
                    intercepted: true);
                Phase = LastShotPhase.MissedShot;
            }
            else
            {
                PassFlightRemainingSeconds = 0.48;
                Phase = LastShotPhase.PassInFlight;
            }
            return true;
        }

        public void SetOffBallShotOrigin(CourtPoint origin)
        {
            if (IsOffBallChallenge && Phase == LastShotPhase.CatchAndShoot && !IsCharging)
                shotOrigin = origin;
        }

        public bool BeginCharge()
        {
            bool freeThrowReady = Phase == LastShotPhase.FreeThrowReady;
            if ((!freeThrowReady && Phase != LastShotPhase.CatchAndShoot) || IsCharging ||
                (!freeThrowReady && RemainingClockSeconds <= 0.0))
                return false;
            IsCharging = true;
            Power = 0.0;
            return true;
        }

        public bool ReleaseShot(double closestDefenderDistance = double.PositiveInfinity,
            double contestStrength = 0.0, double contestRoll = 1.0)
        {
            bool freeThrow = Phase == LastShotPhase.FreeThrowReady;
            if ((!freeThrow && Phase != LastShotPhase.CatchAndShoot) || !IsCharging)
                return false;
            IsCharging = false;
            if (!freeThrow && RemainingClockSeconds <= 0.0)
            {
                Phase = LastShotPhase.BuzzerExpired;
                return false;
            }
            if (!freeThrow) ShotReleasedBeforeBuzzer = true;
            var flightOrigin = freeThrow
                ? FreeThrowOrigin
                : shotOrigin;
            var flightSeconds = ThreePointSpots.FlightSecondsFor(flightOrigin);
            var powerError = (Power - idealPower) / makeWindow;
            var lateral = ((shotSequence * 37) % 17 - 8) * 0.0015;
            var noise = ((shotSequence * 19) % 13 - 6) * 0.012;
            var luck = ((shotSequence++ * 618033 + 271828) % 1000) / 1000.0;
            var launch = shotLauncher.Launch(flightOrigin, flightSeconds, powerError, lateral, noise, luck,
                ShotDifficulty.Normal, new ShotMeter(Power, idealPower));
            ShotFlight = IndoorBallFlight.Simulate(flightOrigin, launch.Velocity, launch.Spin);
            ContestResult = LastShotContestResult.None;
            IsFreeThrowFlight = freeThrow;
            if (!freeThrow)
            {
                FieldGoalMade = ShotFlight.Made;
                ShootingFoul = !IsOffBallChallenge && closestDefenderDistance <= 3.4 && foulRandom.Roll() < 0.33;
                if (!ShootingFoul)
                {
                    ShotFlight = LastShotContest.Resolve(ShotFlight, launch, flightOrigin, contestStrength, contestRoll, out var contest);
                    ContestResult = contest;
                    FieldGoalMade = ShotFlight.Made;
                }
                FoulAndOne = ShootingFoul && FieldGoalMade;
                FreeThrowsRemaining = ShootingFoul ? (FoulAndOne ? 1 : 3) : 0;
            }
            ShotFlightElapsedSeconds = 0.0;
            ShotWillMake = ShotFlight.Made;
            FlightRemainingSeconds = ShotFlight.Duration;
            Phase = LastShotPhase.BallInFlight;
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
            if (dtSeconds <= 0.0 || Phase == LastShotPhase.Idle ||
                Phase == LastShotPhase.GameWinner || Phase == LastShotPhase.MissedShot ||
                Phase == LastShotPhase.BuzzerExpired || Phase == LastShotPhase.Overtime)
                return;

            if (Phase == LastShotPhase.FoulCall)
            {
                foulCallRemainingSeconds -= dtSeconds;
                if (foulCallRemainingSeconds <= 0.0)
                {
                    freeThrowPauseRemainingSeconds = 1.15;
                    Phase = LastShotPhase.FreeThrowPause;
                }
                return;
            }
            if (Phase == LastShotPhase.FreeThrowPause)
            {
                freeThrowPauseRemainingSeconds -= dtSeconds;
                if (freeThrowPauseRemainingSeconds <= 0.0)
                {
                    if (FreeThrowsRemaining > 0)
                        Phase = LastShotPhase.FreeThrowReady;
                    else
                        SettleFoulPossession();
                }
                return;
            }
            if (Phase == LastShotPhase.FreeThrowReady)
            {
                if (IsCharging) Power = Math.Min(100.0, Power + chargeRate * dtSeconds);
                return;
            }
            if (Phase == LastShotPhase.BallInFlight && IsFreeThrowFlight)
            {
                ShotFlightElapsedSeconds += dtSeconds;
                FlightRemainingSeconds -= dtSeconds;
                if (FlightRemainingSeconds <= 0.0)
                {
                    IsFreeThrowFlight = false;
                    if (ShotWillMake)
                    {
                        HomeScore++;
                        FreeThrowsMade++;
                    }
                    FreeThrowsTaken++;
                    FreeThrowsRemaining--;
                    freeThrowPauseRemainingSeconds = FreeThrowsRemaining > 0 ? 1.15 : 1.65;
                    Phase = LastShotPhase.FreeThrowPause;
                }
                return;
            }

            ElapsedSeconds += dtSeconds;

            if (Phase == LastShotPhase.LivePlay && !IsOffBallChallenge && ElapsedSeconds >= Config.PassAtSeconds)
            {
                Phase = LastShotPhase.CatchAndShoot;
            }
            else if (Phase == LastShotPhase.LivePlay && IsOffBallChallenge && RemainingClockSeconds <= 0.0)
            {
                Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, false, false, false, 0,
                    timedOutBeforeRelease: true);
                Phase = LastShotPhase.BuzzerExpired;
            }

            if (Phase == LastShotPhase.PassInFlight)
            {
                PassFlightRemainingSeconds -= dtSeconds;
                if (PassFlightRemainingSeconds <= 0.0)
                {
                    PassFlightRemainingSeconds = 0.0;
                    Phase = LastShotPhase.CatchAndShoot;
                }
            }

            if (Phase == LastShotPhase.CatchAndShoot)
            {
                if (IsCharging)
                    Power = Math.Min(100.0, Power + chargeRate * dtSeconds);
                if (RemainingClockSeconds <= 0.0)
                {
                    IsCharging = false;
                    Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, false, false, false, 0,
                        timedOutBeforeRelease: true);
                    Phase = LastShotPhase.BuzzerExpired;
                }
            }
            else if (Phase == LastShotPhase.BallInFlight)
            {
                // NBA buzzer-beater rule: ball released before 0.00s continues flight & counts!
                ShotFlightElapsedSeconds += dtSeconds;
                FlightRemainingSeconds -= dtSeconds;
                if (FlightRemainingSeconds <= 0.0)
                {
                    if (ShootingFoul)
                    {
                        if (FieldGoalMade) HomeScore += 3;
                        foulCallRemainingSeconds = FoulAndOne ? 2.8 : 4.2;
                        Phase = LastShotPhase.FoulCall;
                        return;
                    }
                    if (ShotWillMake)
                    {
                        Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, true, false, false, 0);
                        HomeScore += Result.Points;
                        Phase = Result.Kind switch
                        {
                            LastShotResultKind.MadeAndWon => LastShotPhase.GameWinner,
                            LastShotResultKind.Overtime => LastShotPhase.Overtime,
                            _ => LastShotPhase.MissedShot
                        };
                    }
                    else
                    {
                        Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, false, false, false, 0);
                        Phase = LastShotPhase.MissedShot;
                    }
                }
            }
        }

        private void SettleFoulPossession()
        {
            Result = LastShotRules.Resolve(Config.ScoreHome, Config.ScoreAway, FieldGoalMade,
                shootingFoul: true, andOne: FoulAndOne, madeFreeThrows: FreeThrowsMade);
            Phase = Result.Kind switch
            {
                LastShotResultKind.MadeAndWon => LastShotPhase.GameWinner,
                LastShotResultKind.Overtime => LastShotPhase.Overtime,
                _ => LastShotPhase.MissedShot
            };
        }

        public void SampleAllActors(Dictionary<string, CourtPoint> destination)
        {
            SampleAllActorsAt(ElapsedSeconds, destination);
        }

        public void SampleAllActorsAt(double elapsedSeconds, Dictionary<string, CourtPoint> destination)
        {
            destination.Clear();
            foreach (var actor in Config.Actors)
                destination[actor.Id] = actor.SamplePosition(elapsedSeconds);
        }
    }
}
