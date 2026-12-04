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
        BuzzerExpired = 6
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

        public LastShotActorTrack(string id, string role, bool isAlly, double heightScale, LastShotWaypoint[] path)
        {
            Id = id;
            Role = role;
            IsAlly = isAlly;
            HeightScale = heightScale;
            Path = path;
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
                    return new CourtPoint
                    {
                        x = a.X + (b.X - a.X) * u,
                        y = 0,
                        z = a.Z + (b.Z - a.Z) * u
                    };
                }
            }
            var last = Path[Path.Length - 1];
            return new CourtPoint { x = last.X, y = 0, z = last.Z };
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
        {
            ChallengeId = id;
            Title = title;
            Subtitle = subtitle;
            ScoreHome = home;
            ScoreAway = away;
            GameClockSeconds = gameClock;
            PassAtSeconds = passAt;
            ShotSpotIndex = spotIndex;
            ShotOrigin = ThreePointSpots.Get(spotIndex).Origin;
            Actors = actors;
        }
    }

    /// <summary>
    /// Exact code-level 1:1 port of frozen web v2.49.16 src/modes/last-shot/ (config.js + sequence.js + squad.js):
    /// 5v5 piecewise-linear choreography, double-team kickout pass at PassAt, NBA buzzer-beater rule
    /// (shots released before 0.00s count in flight), and win/loss scoring evaluation.
    /// </summary>
    public sealed class LastShotSession
    {
        public static readonly LastShotChallengeConfig Finals98 = new LastShotChallengeConfig(
            "ls-tribute-finals", "THE LAST SHOT", "总决赛 · 第四节最后 7 秒",
            85, 86, 7.0, 4.6, 3, // Right Wing 45°
            new[]
            {
                new LastShotActorTrack("ally0", "handler", true, 0.94, new[]
                {
                    new LastShotWaypoint(0.0, 0.2, 3.8), new LastShotWaypoint(0.7, 1.5, 2.2),
                    new LastShotWaypoint(1.5, -0.6, 0.6), new LastShotWaypoint(2.3, -2.6, -0.4),
                    new LastShotWaypoint(3.1, -1.4, -1.9), new LastShotWaypoint(3.9, -2.8, -3.0),
                    new LastShotWaypoint(4.6, -2.9, -3.4)
                }),
                new LastShotActorTrack("ally1", "spacer", true, 0.99, new[]
                {
                    new LastShotWaypoint(0.0, -6.4, -4.0), new LastShotWaypoint(1.6, -7.2, -6.2),
                    new LastShotWaypoint(3.0, -5.6, -6.8), new LastShotWaypoint(4.6, -7.1, -6.0)
                }),
                new LastShotActorTrack("ally2", "spacer", true, 1.04, new[]
                {
                    new LastShotWaypoint(0.0, -4.0, 1.2), new LastShotWaypoint(1.7, -5.4, -1.4),
                    new LastShotWaypoint(3.2, -4.2, -2.6), new LastShotWaypoint(4.6, -5.2, -0.9)
                }),
                new LastShotActorTrack("ally3", "big", true, 1.12, new[]
                {
                    new LastShotWaypoint(0.0, -0.8, -5.6), new LastShotWaypoint(1.8, 0.6, -6.8),
                    new LastShotWaypoint(3.2, -0.4, -7.0), new LastShotWaypoint(4.6, 0.6, -6.8)
                }),
                new LastShotActorTrack("foe0", "onBall", false, 1.02, new[]
                {
                    new LastShotWaypoint(0.0, 6.2, -4.2), new LastShotWaypoint(2.6, 5.6, -5.4),
                    new LastShotWaypoint(3.8, 5.4, -5.6), new LastShotWaypoint(4.6, 5.45, -4.9),
                    new LastShotWaypoint(6.2, 5.48, -4.36)
                }),
                new LastShotActorTrack("foe1", "onHandler", false, 0.96, new[]
                {
                    new LastShotWaypoint(0.0, 0.5, 2.75), new LastShotWaypoint(1.5, -0.5, -0.45),
                    new LastShotWaypoint(3.1, -1.3, -2.95), new LastShotWaypoint(4.6, -2.8, -4.45)
                }),
                new LastShotActorTrack("foe2", "help", false, 1.06, new[]
                {
                    new LastShotWaypoint(0.0, -0.2, -4.4), new LastShotWaypoint(1.8, -1.2, -5.6),
                    new LastShotWaypoint(3.6, -3.85, -4.35), new LastShotWaypoint(4.6, -4.05, -4.25)
                }),
                new LastShotActorTrack("foe3", "wing", false, 1.01, new[]
                {
                    new LastShotWaypoint(0.0, -5.2, -2.6), new LastShotWaypoint(4.6, -6.3, -5.2)
                }),
                new LastShotActorTrack("foe4", "rim", false, 1.14, new[]
                {
                    new LastShotWaypoint(0.0, -0.45, -6.7), new LastShotWaypoint(4.6, -0.4, -7.5)
                })
            });

        public static readonly LastShotChallengeConfig GameSeven = new LastShotChallengeConfig(
            "ls-game-seven", "GAME SEVEN", "抢七 · 第四节最后 6 秒",
            98, 100, 6.4, 4.2, 2, // Top of Key
            new[]
            {
                new LastShotActorTrack("ally0", "handler", true, 0.95, new[]
                {
                    new LastShotWaypoint(0.0, 0.4, 3.6), new LastShotWaypoint(2.1, 3.8, -1.5),
                    new LastShotWaypoint(4.2, 5.4, -5.2)
                }),
                new LastShotActorTrack("foe0", "onBall", false, 1.02, new[]
                {
                    new LastShotWaypoint(0.0, -1.8, -2.2), new LastShotWaypoint(4.2, -0.6, -2.8),
                    new LastShotWaypoint(5.8, -0.2, -1.4)
                })
            });

        public static readonly LastShotChallengeConfig CornerBuried = new LastShotChallengeConfig(
            "ls-corner-buried", "CORNER BURIED", "客场绝境 · 最后 6 秒底角三分",
            92, 92, 6.0, 3.6, 0, // Left Corner
            new[]
            {
                new LastShotActorTrack("ally0", "handler", true, 0.96, new[]
                {
                    new LastShotWaypoint(0.0, 0.6, 2.6), new LastShotWaypoint(1.8, -0.8, -1.8),
                    new LastShotWaypoint(3.6, -3.0, -4.6)
                }),
                new LastShotActorTrack("foe0", "onBall", false, 1.04, new[]
                {
                    new LastShotWaypoint(0.0, -5.6, -0.4), new LastShotWaypoint(3.6, -5.6, -2.8),
                    new LastShotWaypoint(5.2, -5.5, -3.2)
                }),
                new LastShotActorTrack("foe2", "help", false, 1.08, new[]
                {
                    new LastShotWaypoint(0.0, -2.4, -5.8), new LastShotWaypoint(3.6, -4.1, -4.1)
                })
            });

        public static readonly LastShotChallengeConfig TMac35s = new LastShotChallengeConfig(
            "ls-tmac-35s", "T-MAC 35s · 13 PTS", "麦迪时刻 · 最后 35 秒 13 分（4 回合）",
            68, 76, 39.0, 2.2, 1, // Left Wing / Top 3PT
            new[]
            {
                new LastShotActorTrack("ally0", "big", true, 1.16, new[]
                {
                    new LastShotWaypoint(0.0, -1.2, -4.5), new LastShotWaypoint(2.2, -2.0, -3.2)
                }),
                new LastShotActorTrack("foe0", "onBall", false, 1.02, new[]
                {
                    new LastShotWaypoint(0.0, -4.8, -1.2), new LastShotWaypoint(2.2, -5.1, -2.0)
                })
            });

        public static readonly LastShotChallengeConfig OffBall12s = new LastShotChallengeConfig(
            "ls-offball", "弱侧的十二秒", "抢七 · 五对五无球跑位实战",
            98, 100, 12.0, 4.2, 2, // Top of Key weakside cut
            GameSeven.Actors);

        public static readonly LastShotChallengeConfig[] AllChallenges =
        {
            Finals98, GameSeven, CornerBuried, TMac35s, OffBall12s
        };

        /// <summary>
        /// Deterministic UTC daily challenge rotation across the 4 primary Last Shot challenges.
        /// </summary>
        public static LastShotChallengeConfig GetDailyChallenge(DateTime utcNow)
        {
            int dayIndex = (int)(utcNow.Date - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;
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

        private readonly double idealPower;
        private readonly double chargeRate;
        private readonly double makeWindow;

        public LastShotSession(LastShotChallengeConfig config, double idealPower = 74.0, double chargeRate = 95.0, double makeWindow = 7.5)
        {
            Config = config ?? Finals98;
            this.idealPower = idealPower;
            this.chargeRate = chargeRate;
            this.makeWindow = makeWindow;
            HomeScore = Config.ScoreHome;
            AwayScore = Config.ScoreAway;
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
        }

        public bool BeginCharge()
        {
            if (Phase != LastShotPhase.CatchAndShoot || IsCharging || RemainingClockSeconds <= 0.0)
                return false;
            IsCharging = true;
            Power = 0.0;
            return true;
        }

        public bool ReleaseShot()
        {
            if (Phase != LastShotPhase.CatchAndShoot || !IsCharging)
                return false;
            IsCharging = false;
            if (RemainingClockSeconds <= 0.0)
            {
                Phase = LastShotPhase.BuzzerExpired;
                return false;
            }
            ShotReleasedBeforeBuzzer = true;
            ShotWillMake = Math.Abs(Power - idealPower) <= makeWindow;
            FlightRemainingSeconds = ThreePointSpots.FlightSecondsFor(Config.ShotOrigin);
            Phase = LastShotPhase.BallInFlight;
            return true;
        }

        public void Advance(double dtSeconds)
        {
            if (dtSeconds <= 0.0 || Phase == LastShotPhase.Idle ||
                Phase == LastShotPhase.GameWinner || Phase == LastShotPhase.MissedShot || Phase == LastShotPhase.BuzzerExpired)
                return;

            ElapsedSeconds += dtSeconds;

            if (Phase == LastShotPhase.LivePlay && ElapsedSeconds >= Config.PassAtSeconds)
            {
                Phase = LastShotPhase.CatchAndShoot;
            }

            if (Phase == LastShotPhase.CatchAndShoot)
            {
                if (IsCharging)
                    Power = Math.Min(100.0, Power + chargeRate * dtSeconds);
                if (RemainingClockSeconds <= 0.0)
                {
                    IsCharging = false;
                    Phase = LastShotPhase.BuzzerExpired;
                }
            }
            else if (Phase == LastShotPhase.BallInFlight)
            {
                // NBA buzzer-beater rule: ball released before 0.00s continues flight & counts!
                FlightRemainingSeconds -= dtSeconds;
                if (FlightRemainingSeconds <= 0.0)
                {
                    if (ShotWillMake)
                    {
                        HomeScore += 3;
                        Phase = HomeScore > AwayScore ? LastShotPhase.GameWinner : LastShotPhase.MissedShot;
                    }
                    else
                    {
                        Phase = LastShotPhase.MissedShot;
                    }
                }
            }
        }

        public void SampleAllActors(Dictionary<string, CourtPoint> destination)
        {
            destination.Clear();
            foreach (var actor in Config.Actors)
                destination[actor.Id] = actor.SamplePosition(ElapsedSeconds);
        }
    }
}
