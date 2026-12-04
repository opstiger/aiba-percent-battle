using System;
using System.Collections.Generic;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public readonly struct RackRushShotSettings
    {
        public readonly CourtPoint Origin;
        public readonly double FlightSeconds;
        public readonly double IdealPower;
        public readonly double ChargeRate;
        public readonly double SweetZone;

        public RackRushShotSettings(CourtPoint origin, double flightSeconds, double idealPower, double chargeRate, double sweetZone)
        {
            if (!(flightSeconds > 0 && idealPower > 0 && idealPower <= 100 && chargeRate > 0 && sweetZone > 0) ||
                !double.IsFinite(flightSeconds) || !double.IsFinite(chargeRate) || !double.IsFinite(sweetZone))
                throw new ArgumentOutOfRangeException(nameof(idealPower), "Flight time, charge rate, ideal power and sweet zone must describe a valid shot.");
            Origin = origin;
            FlightSeconds = flightSeconds;
            IdealPower = idealPower;
            ChargeRate = chargeRate;
            SweetZone = sweetZone;
        }
    }

    public readonly struct RackRushLevelResult
    {
        public readonly int Level;
        public readonly int Score;
        public readonly int Target;
        public readonly int Attempts;
        public readonly int Makes;
        public readonly bool Passed;

        internal RackRushLevelResult(int level, int score, int target, int attempts, int makes, bool passed)
        {
            Level = level;
            Score = score;
            Target = target;
            Attempts = attempts;
            Makes = makes;
            Passed = passed;
        }
    }

    public readonly struct RackRushRefillState
    {
        public readonly int SlotIndex;
        public readonly float Progress;

        internal RackRushRefillState(int slotIndex, float progress)
        {
            SlotIndex = slotIndex;
            Progress = progress;
        }
    }

    public readonly struct RackRushFlightPose
    {
        public readonly int ShotId;
        public readonly CourtPoint Position;
        public readonly double AgeSeconds;
        public readonly double ApproachSeconds;

        internal RackRushFlightPose(int shotId, CourtPoint position, double ageSeconds, double approachSeconds)
        {
            ShotId = shotId;
            Position = position;
            AgeSeconds = ageSeconds;
            ApproachSeconds = approachSeconds;
        }
    }

    /// <summary>Fixed-step indoor Classic Rack Rush. The caller owns input and animation.</summary>
    public sealed class ClassicRackRush
    {
        public const int TicksPerSecond = 60;
        private const int ReleaseDelayTicks = 6;
        private const double PickupSeconds = .64;
        private const int RackCapacity = 5;
        private const int RefillTicks = 74;
        private const int AssistantResetTicks = 14;
        private const int BetweenLevelsTicks = 258;
        private const int Speed100Target = 100;
        private const int Speed100MaxTicks = 300 * TicksPerSecond;
        private const int ContestSeconds = 70;
        private const int ContestTotalBalls = 25;
        private const int ContestMoneyRack = 3;

        private static readonly Level[] Levels =
        {
            new Level(30, 1.35, 18, 20, 22),
            new Level(35, 1.25, 26, 30, 34),
            new Level(40, 1.15, 36, 42, 48),
            new Level(40, 1.05, 48, 56, 64),
            new Level(45, .95, 62, 72, 80),
            new Level(30, .90, 0, 0, 0)
        };

        private readonly RackRushShotSettings settings;
        private readonly ShotDifficulty difficulty;
        private readonly uint seed;
        private readonly GameModeKind mode;
        private readonly IndoorShotLauncher launcher = new();
        private readonly List<ActiveShot> flights = new();
        private readonly List<RackRushLevelResult> levels = new();
        private readonly List<RackRushNotice> notices = new();
        private ShotRandom random;
        private PendingRelease? pending;
        private long runId;
        private long lastCommand;
        private long lastEvent;
        private int simTick;
        private int levelIndex;
        private int levelScore;
        private int levelAttempts;
        private int levelMakes;
        private int chargeStart;
        private int nextPickup;
        private int refillAt;
        private int betweenUntil;
        private int shotId;
        private bool paused;
        private bool held;
        private bool charging;
        private bool finished;
        private bool between;

        public int Tick { get; private set; }
        public int ElapsedTicks => simTick;
        public int RemainingTicks { get; private set; }
        public int Score { get; private set; }
        public int RackStock { get; private set; }
        public int Attempts { get; private set; }
        public int Makes { get; private set; }
        public int CurrentStreak { get; private set; }
        public int BestStreak { get; private set; }
        public GameModeKind Mode => mode;
        public int ActiveSpotIndex { get; private set; } = 2;
        public string ActiveSpotLabel => ThreePointSpots.LabelFor(ActiveSpotIndex);
        public int ContestMoneyRackIndex => ContestMoneyRack;
        public int LevelScore => levelScore;
        public int LevelTarget => runId == 0 ? 0 : mode switch
        {
            GameModeKind.RackRushSpeed100 => Speed100Target,
            GameModeKind.ThreePointContest => 20,
            GameModeKind.FreePractice => 0,
            _ => Levels[levelIndex].Target(difficulty)
        };
        public bool PowerMeterVisible => runId != 0 && (mode != GameModeKind.RackRushClassic || (levelIndex switch
        {
            0 or 1 => true,
            2 => RemainingTicks > (Levels[levelIndex].Seconds - 10) * TicksPerSecond,
            3 => levelAttempts < 5,
            _ => false
        }));
        public bool HasHeldBall => held && !finished && !between && (mode == GameModeKind.FreePractice || RemainingTicks > 0);
        public bool ReleasePending => pending.HasValue;
        public bool IsMoneyBallInHand => (HasHeldBall || ReleasePending) && NextShotIsMoneyBall;
        public bool BallInFlight => flights.Count != 0;
        public bool IsFinished => finished;
        public bool CanShoot => HasHeldBall && !paused && !charging;
        public bool Completed { get; private set; }
        public double Power => charging ? Math.Min(100, (simTick - chargeStart) * settings.ChargeRate / TicksPerSecond) : 0;
        public IReadOnlyList<RackRushNotice> Notices => notices;
        public IReadOnlyList<RackRushLevelResult> LevelResults => levels;

        public ClassicRackRush(RackRushShotSettings settings, ShotDifficulty difficulty, uint seed, GameModeKind mode = GameModeKind.RackRushClassic)
        {
            this.settings = settings;
            this.difficulty = difficulty;
            this.seed = seed;
            this.mode = mode;
            ActiveSpotIndex = mode == GameModeKind.ThreePointContest ? 0 : 2;
            random = new ShotRandom(seed);
        }

        public void SetPracticeSpot(int spotIndex)
        {
            if (mode != GameModeKind.FreePractice) return;
            ActiveSpotIndex = ((spotIndex % ThreePointSpots.All.Length) + ThreePointSpots.All.Length) % ThreePointSpots.All.Length;
        }

        private CourtPoint ActiveOrigin =>
            mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice
                ? ThreePointSpots.Get(ActiveSpotIndex).Origin
                : settings.Origin;

        private double ActiveFlightSeconds =>
            mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice
                ? ThreePointSpots.FlightSecondsFor(ActiveOrigin)
                : settings.FlightSeconds;

        public bool TryApply(RackRushCommand command)
        {
            if (command.kind == RackRushInput.Start || command.kind == RackRushInput.Retry)
            {
                if (command.runId <= runId || command.sequence != 1 || command.tick != 0 ||
                    (command.kind == RackRushInput.Retry && runId == 0))
                    return false;
                Reset(command.runId);
                return true;
            }

            if (runId == 0 || command.runId != runId || command.tick != Tick || command.sequence <= lastCommand || finished)
                return false;

            switch (command.kind)
            {
                case RackRushInput.Pause when !paused:
                    paused = true;
                    charging = false;
                    break;
                case RackRushInput.Resume when paused:
                    paused = false;
                    break;
                case RackRushInput.BeginCharge when CanShoot:
                    charging = true;
                    chargeStart = simTick;
                    break;
                case RackRushInput.Release when charging && !paused:
                    QueueRelease();
                    break;
                case RackRushInput.CancelCharge when charging && !paused:
                    charging = false;
                    break;
                default:
                    return false;
            }

            lastCommand = command.sequence;
            return true;
        }

        public void Advance()
        {
            if (runId == 0 || finished) return;
            Tick++;
            if (paused) return;
            simTick++;

            if (between)
            {
                if (simTick >= betweenUntil) BeginLevel(levelIndex + 1);
                return;
            }

            if (mode != GameModeKind.FreePractice && RemainingTicks > 0)
            {
                RemainingTicks--;
                if (RemainingTicks == 0 && charging) QueueRelease();
            }

            if (pending is PendingRelease next && next.Tick <= simTick) Launch(next);
            for (var i = 0; i < flights.Count;)
            {
                var shot = flights[i];
                var age = SecondsSince(shot.StartTick);
                if (!shot.Resolved && age >= shot.ScoreEvent.Seconds)
                {
                    shot.Resolved = true;
                    var points = shot.Ball.Made ? shot.Value : 0;
                    Score += points;
                    levelScore += points;
                    if (shot.Ball.Made)
                    {
                        Makes++;
                        levelMakes++;
                        CurrentStreak++;
                        if (CurrentStreak > BestStreak) BestStreak = CurrentStreak;
                    }
                    else
                    {
                        CurrentStreak = 0;
                    }
                    Publish(RackRushEvent.ShotResolved, shot.Id, shot.ScoreEvent.Position, shot.Ball.Made, points);
                }
                if (age >= shot.Ball.Duration) flights.RemoveAt(i);
                else i++;
            }

            if (mode == GameModeKind.RackRushSpeed100 && Score >= Speed100Target)
            {
                FinishSingleStageRun(passed: true);
                return;
            }

            if (mode == GameModeKind.ThreePointContest && Attempts >= ContestTotalBalls)
            {
                if (pending == null && flights.Count == 0) FinishSingleStageRun(passed: Score >= LevelTarget);
                return;
            }

            if (mode != GameModeKind.FreePractice && RemainingTicks == 0)
            {
                // The buzzer can arrive while the final shot is still in the release animation.
                if (pending == null && flights.Count == 0)
                {
                    if (mode == GameModeKind.RackRushClassic) FinishLevel();
                    else FinishSingleStageRun(passed: mode == GameModeKind.ThreePointContest && Score >= LevelTarget);
                }
                return;
            }

            if (mode == GameModeKind.ThreePointContest)
            {
                if (!held && pending == null && simTick >= nextPickup && Attempts < ContestTotalBalls)
                {
                    if (RackStock == 0)
                    {
                        ActiveSpotIndex = Math.Min(ThreePointSpots.All.Length - 1, Attempts / RackCapacity);
                        RackStock = RackCapacity;
                    }
                    TakeBall();
                }
                return;
            }

            if (refillAt != 0 && simTick >= refillAt)
            {
                RackStock++;
                refillAt = RackStock <= RackCapacity - 2 ? simTick + AssistantResetTicks + RefillTicks : 0;
            }
            if (!held && pending == null && simTick >= nextPickup && RackStock > 0) TakeBall();
        }

        public bool TryGetRefill(out RackRushRefillState refill)
        {
            var ticksUntilRefill = refillAt - simTick;
            if (refillAt == 0 || RemainingTicks == 0 || between || finished || ticksUntilRefill > RefillTicks)
            {
                refill = default;
                return false;
            }

            refill = new RackRushRefillState(RackStock, 1f - ticksUntilRefill / (float)RefillTicks);
            return true;
        }

        public void ClearNotices() => notices.Clear();

        public void CopyFlightPoses(List<RackRushFlightPose> destination)
        {
            destination.Clear();
            foreach (var shot in flights)
            {
                var age = SecondsSince(shot.StartTick);
                destination.Add(new RackRushFlightPose(shot.Id, PositionAt(shot, age), age, shot.ApproachSeconds));
            }
        }

        public RackRushSnapshot Snapshot()
        {
            var latest = flights.Count == 0 ? null : flights[flights.Count - 1];
            var phase = finished ? RackRushPhase.Finished : between ? RackRushPhase.BetweenLevels :
                charging ? RackRushPhase.Charging : latest != null ? RackRushPhase.Flight :
                CanShoot ? RackRushPhase.Ready : RackRushPhase.WaitingForBall;
            var position = latest == null ? ActiveOrigin : PositionAt(latest, SecondsSince(latest.StartTick));
            return new RackRushSnapshot
            {
                runId = runId, tick = Tick, lastEventSequence = lastEvent, remainingTicks = RemainingTicks,
                level = runId == 0 ? 0 : levelIndex + 1, totalScore = Score, paused = paused, phase = phase,
                releasePending = ReleasePending,
                shotId = latest?.Id ?? shotId,
                ballPosition = position
            };
        }

        private void Reset(long id)
        {
            runId = id;
            Tick = simTick = Score = Attempts = Makes = CurrentStreak = BestStreak = shotId = 0;
            lastCommand = 1;
            lastEvent = 0;
            paused = finished = Completed = false;
            ActiveSpotIndex = mode == GameModeKind.ThreePointContest ? 0 : 2;
            random = new ShotRandom(seed);
            flights.Clear();
            levels.Clear();
            notices.Clear();
            BeginLevel(0);
        }

        private void BeginLevel(int index)
        {
            levelIndex = index;
            RemainingTicks = mode switch
            {
                GameModeKind.RackRushSpeed100 => Speed100MaxTicks,
                GameModeKind.ThreePointContest => ContestSeconds * TicksPerSecond,
                GameModeKind.FreePractice => 60 * TicksPerSecond,
                _ => Levels[index].Seconds * TicksPerSecond
            };
            levelScore = levelAttempts = levelMakes = 0;
            RackStock = RackCapacity;
            refillAt = nextPickup = 0;
            between = charging = held = false;
            pending = null;
            TakeBall();
        }

        private void TakeBall()
        {
            RackStock--;
            held = true;
            if (mode != GameModeKind.ThreePointContest && RackStock <= RackCapacity - 2 && refillAt == 0)
                refillAt = simTick + RefillTicks;
            Publish(RackRushEvent.BallReady, shotId, ActiveOrigin);
        }

        private bool NextShotIsMoneyBall => mode switch
        {
            GameModeKind.ThreePointContest => ActiveSpotIndex == ContestMoneyRack || (Attempts % RackCapacity) == (RackCapacity - 1),
            GameModeKind.FreePractice => false,
            _ => (levelAttempts + 1) % 5 == 0
        };

        private void QueueRelease()
        {
            int worth = mode switch
            {
                GameModeKind.RackRushSpeed100 => NextShotIsMoneyBall ? 4 : 3,
                GameModeKind.ThreePointContest => NextShotIsMoneyBall ? 2 : 1,
                GameModeKind.FreePractice => 1,
                _ => (NextShotIsMoneyBall ? 3 : 2) + (RemainingTicks <= 10 * TicksPerSecond ? 1 : 0)
            };
            pending = new PendingRelease(simTick + ReleaseDelayTicks, Power, worth);
            held = charging = false;
        }

        private void Launch(PendingRelease next)
        {
            pending = null;
            Attempts++;
            levelAttempts++;
            shotId++;
            // The frozen JS release path consumes a legacy outcome draw before its physical launch draws.
            random.Roll();
            var lateral = -.035 + random.Roll() * .07;
            var noise = random.Gaussian();
            var luck = random.Roll();
            var powerError = (next.Power - settings.IdealPower) / Math.Max(.5, settings.SweetZone);
            var origin = ActiveOrigin;
            var flightSeconds = ActiveFlightSeconds;
            var launch = launcher.Launch(origin, flightSeconds, powerError, lateral, noise, luck,
                difficulty, new ShotMeter(next.Power, settings.IdealPower));
            var ball = IndoorBallFlight.Simulate(origin, launch.Velocity, launch.Spin);
            BallFlightEvent scoreEvent = null;
            var scoreKind = ball.Made ? BallEventKind.Made : BallEventKind.Decided;
            double? approach = null;
            foreach (var notice in ball.Events)
            {
                if (notice.Kind is BallEventKind.Rim or BallEventKind.Board or BallEventKind.Connector
                    or BallEventKind.Net or BallEventKind.Made or BallEventKind.Decided)
                    approach ??= notice.Seconds;
                if (notice.Kind == scoreKind) scoreEvent ??= notice;
            }
            if (scoreEvent == null) throw new InvalidOperationException("Ball flight has no scoring decision.");
            flights.Add(new ActiveShot(shotId, simTick, next.Value, ball, scoreEvent, approach ?? scoreEvent.Seconds));
            var feedDelay = Math.Max(.06, Levels[levelIndex].FeedSeconds -
                settings.IdealPower / Math.Max(1, settings.ChargeRate) - PickupSeconds);
            nextPickup = simTick + TicksFor(feedDelay + PickupSeconds);
            Publish(RackRushEvent.BallReleased, shotId, origin);
        }

        private void FinishSingleStageRun(bool passed)
        {
            levels.Add(new RackRushLevelResult(1, levelScore, LevelTarget, levelAttempts, levelMakes, passed));
            Publish(RackRushEvent.LevelEnded, shotId, ActiveOrigin);
            finished = true;
            Completed = passed;
            Publish(RackRushEvent.RunEnded, shotId, ActiveOrigin);
        }

        private void FinishLevel()
        {
            var final = levelIndex == Levels.Length - 1;
            var target = LevelTarget;
            var passed = final || levelScore >= target;
            levels.Add(new RackRushLevelResult(levelIndex + 1, levelScore, target, levelAttempts, levelMakes, passed));
            Publish(RackRushEvent.LevelEnded, shotId, settings.Origin);
            if (final || !passed)
            {
                finished = true;
                Completed = final;
                Publish(RackRushEvent.RunEnded, shotId, settings.Origin);
            }
            else
            {
                between = true;
                betweenUntil = simTick + BetweenLevelsTicks;
            }
        }

        private void Publish(RackRushEvent kind, int id, CourtPoint position, bool made = false, int points = 0)
            => notices.Add(new RackRushNotice
            {
                runId = runId, sequence = ++lastEvent, tick = Tick, kind = kind,
                shotId = id, ballPosition = position, made = made, points = points
            });

        private CourtPoint PositionAt(ActiveShot shot, double age)
            => age == 0 ? settings.Origin : shot.Ball.SampleAt(age).Position;

        private double SecondsSince(int start) => (simTick - start) / (double)TicksPerSecond;
        private static int TicksFor(double seconds) => (int)Math.Ceiling(seconds * TicksPerSecond);

        private readonly struct Level
        {
            public readonly int Seconds;
            public readonly double FeedSeconds;
            private readonly int easy, normal, hard;
            public Level(int seconds, double feedSeconds, int easy, int normal, int hard)
            {
                Seconds = seconds;
                FeedSeconds = feedSeconds;
                this.easy = easy;
                this.normal = normal;
                this.hard = hard;
            }
            public int Target(ShotDifficulty difficulty) => difficulty == ShotDifficulty.Easy ? easy
                : difficulty == ShotDifficulty.Hard ? hard : normal;
        }

        private readonly struct PendingRelease
        {
            public readonly int Tick;
            public readonly double Power;
            public readonly int Value;
            public PendingRelease(int tick, double power, int value) { Tick = tick; Power = power; Value = value; }
        }

        private sealed class ActiveShot
        {
            public readonly int Id, StartTick, Value;
            public readonly BallFlight Ball;
            public readonly BallFlightEvent ScoreEvent;
            public readonly double ApproachSeconds;
            public bool Resolved;
            public ActiveShot(int id, int startTick, int value, BallFlight ball, BallFlightEvent scoreEvent, double approachSeconds)
            {
                Id = id;
                StartTick = startTick;
                Value = value;
                Ball = ball;
                ScoreEvent = scoreEvent;
                ApproachSeconds = approachSeconds;
            }
        }
    }
}
