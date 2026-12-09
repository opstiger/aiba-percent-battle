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
        private const int BattleTarget = 100;
        private const int BattleReloadTicks = 10 * TicksPerSecond;
        private const int SuperStreakMax = 2;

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
        private ShotRandom oppRandom;
        private readonly PanoramicArcController panoramic = new PanoramicArcController();
        private VenuePhysicsProfile physicsProfile = CourtPhysicsModifiers.IndoorStandard;
        private readonly int[] battleSpotStock = new int[8];
        private readonly int[] battleSpotReadyTick = new int[8];
        private int superSeenMe;
        private int superSeenOpp;
        private int oppNextShotTick;
        private PendingRelease? pending;
        private long runId;
        private long lastCommand;
        private long lastEvent;
        private int simTick;
        private int preferredRackSpot = 2;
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
        private double gearSweetMultiplier = 1.0;
        private double gearChargeMultiplier = 1.0;
        private double gearClutchBonus;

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
        public PanoramicArcController Panoramic => panoramic;
        public VenuePhysicsProfile PhysicsProfile => physicsProfile;
        public void SetPhysicsProfile(VenuePhysicsProfile profile) => physicsProfile = profile;
        public string ActiveSpotLabel => mode == GameModeKind.PercentBattle
            ? PercentBattleSpots.Get(ActiveSpotIndex).Label
            : (mode == GameModeKind.Panoramic ? panoramic.ZoneLabel() : ThreePointSpots.LabelFor(ActiveSpotIndex));
        public int ActiveBattleSpotPoints => mode == GameModeKind.PercentBattle
            ? PercentBattleSpots.Get(ActiveSpotIndex).Points
            : 3;
        public int OpponentScore { get; private set; }
        public int OpponentSpotIndex { get; private set; } = 4;

        /// <summary>
        /// TT-05: when true, the numeric opponent simulation is suspended and a visual
        /// PercentBattleOpponentVisualController drives opponent attempts instead. The score
        /// rules themselves are unchanged: results still flow through ReportOpponentShotResult.
        /// Default false, so every existing mode behaves exactly as before.
        /// </summary>
        public bool OpponentVisualDriven { get; set; }

        /// <summary>
        /// TT-07: when true, the Panoramic auto-serve is suspended and a
        /// PanoramicCallForBallController serves balls on demand (call-for-ball
        /// gesture or tap). Default false, so every existing mode behaves
        /// exactly as before. The controller re-asserts this every frame while
        /// it is mounted (TT-05 pattern); Reset leaves it alone.
        /// </summary>
        public bool PanoramicCallForBallDriven { get; set; }

        /// <summary>
        /// TT-07: when true, the panoramic arc freezes — the player is locked
        /// to the stance they caught the ball in (panoramic.js: the player must
        /// be stopped before calling for the ball, and stays put after the
        /// catch). Set by the controller on the catch, cleared when the ball
        /// leaves the hands, and cleared by Reset.
        /// </summary>
        public bool PanoramicStationLocked { get; set; }
        public int SuperStock { get; private set; }
        public int SuperStreak { get; private set; }
        public bool SuperChanceOpen => mode == GameModeKind.PercentBattle && SuperStock > 0;
        public int ContestMoneyRackIndex => ContestMoneyRack;
        public int LevelScore => levelScore;
        public int LevelTarget => runId == 0 ? 0 : mode switch
        {
            GameModeKind.RackRushSpeed100 => Speed100Target,
            GameModeKind.PercentBattle => BattleTarget,
            GameModeKind.ThreePointContest => 20,
            GameModeKind.FreePractice => 0,
            GameModeKind.Panoramic => 0,
            _ => Levels[levelIndex].TargetFor(difficulty)
        };
        public bool PowerMeterVisible => runId != 0 && (mode != GameModeKind.RackRushClassic || (levelIndex switch
        {
            0 or 1 => true,
            2 => RemainingTicks > (Levels[levelIndex].Seconds - 10) * TicksPerSecond,
            3 => levelAttempts < 5,
            _ => false
        }));
        public bool HasHeldBall => held && !finished && !between && (mode == GameModeKind.FreePractice || mode == GameModeKind.PercentBattle || mode == GameModeKind.Panoramic || RemainingTicks > 0);
        public bool ReleasePending => pending.HasValue;
        public bool IsMoneyBallInHand => (HasHeldBall || ReleasePending) && NextShotIsMoneyBall;
        public bool BallInFlight => flights.Count != 0;
        public bool IsFinished => finished;
        public bool CanShoot => HasHeldBall && !paused && !charging;
        /// <summary>TT-06: warmup end gate needs the raw charging flag (Web practice.js !G.charging).</summary>
        public bool Charging => charging;
        public bool Completed { get; private set; }
        public double Power => charging ? Math.Min(100, (simTick - chargeStart) * settings.ChargeRate * gearChargeMultiplier / TicksPerSecond) : 0;
        public IReadOnlyList<RackRushNotice> Notices => notices;
        public IReadOnlyList<RackRushLevelResult> LevelResults => levels;

        /// <summary>Gear lab bonus from the single active item (aim -> sweet zone, speed -> charge rate,
        /// clutch -> extra sweet zone inside the clutch window). Mirrors the frozen web gear.mods().</summary>
        public void SetGearModifiers(double aimMultiplier, double chargeMultiplier, double clutchBonus)
        {
            gearSweetMultiplier = aimMultiplier > 0 && double.IsFinite(aimMultiplier) ? aimMultiplier : 1.0;
            gearChargeMultiplier = chargeMultiplier > 0 && double.IsFinite(chargeMultiplier) ? chargeMultiplier : 1.0;
            gearClutchBonus = clutchBonus > 0 && double.IsFinite(clutchBonus) ? clutchBonus : 0.0;
        }

        public bool ClutchWindowActive =>
            (mode == GameModeKind.PercentBattle && Math.Max(levelScore, OpponentScore) >= 85) ||
            (RemainingTicks > 0 && RemainingTicks <= 10 * TicksPerSecond);

        private double ClutchFactor => gearClutchBonus > 0 && ClutchWindowActive ? 1.0 + gearClutchBonus : 1.0;

        public ClassicRackRush(RackRushShotSettings settings, ShotDifficulty difficulty, uint seed, GameModeKind mode = GameModeKind.RackRushClassic)
        {
            this.settings = settings;
            this.difficulty = difficulty;
            this.seed = seed;
            this.mode = mode;
            ActiveSpotIndex = mode == GameModeKind.ThreePointContest
                ? 0
                : (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100 ? preferredRackSpot : 2);
            random = new ShotRandom(seed);
            oppRandom = new ShotRandom(seed ^ 0x9E3779B9u);
        }

        public int PreferredRackSpot => preferredRackSpot;

        public void SetRackRushSpot(int spotIndex)
        {
            int count = ThreePointSpots.All.Length;
            preferredRackSpot = count > 0 ? ((spotIndex % count) + count) % count : 2;
            if (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100)
                ActiveSpotIndex = preferredRackSpot;
        }

        public void SetPracticeSpot(int spotIndex)
        {
            if (mode == GameModeKind.FreePractice)
            {
                ActiveSpotIndex = ((spotIndex % ThreePointSpots.All.Length) + ThreePointSpots.All.Length) % ThreePointSpots.All.Length;
                return;
            }
            if (mode == GameModeKind.PercentBattle)
                TrySetBattleSpot(spotIndex);
        }

        public bool TrySetBattleSpot(int spotIndex)
        {
            if (mode != GameModeKind.PercentBattle || finished || charging) return false;
            RefreshBattleSpots();
            int idx = ((spotIndex % PercentBattleSpots.All.Length) + PercentBattleSpots.All.Length) % PercentBattleSpots.All.Length;
            if (!IsBattleSpotAvailable(idx)) return false;
            ActiveSpotIndex = idx;
            RackStock = idx < 5 ? Math.Max(1, battleSpotStock[idx]) : 1;
            return true;
        }

        public bool TryJumpToSuperSpot()
        {
            return mode == GameModeKind.PercentBattle && SuperStock > 0 && TrySetBattleSpot(7);
        }

        public bool IsBattleSpotAvailable(int idx)
        {
            if (idx < 0 || idx >= PercentBattleSpots.All.Length) return false;
            if (idx == 7) return SuperStock > 0;
            if (idx < 5) return battleSpotStock[idx] > 0;
            return simTick >= battleSpotReadyTick[idx];
        }

        public CourtPoint CurrentShooterOrigin => ActiveOrigin;

        private bool UsesNonDefaultRackSpot =>
            (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100) && ActiveSpotIndex != 2;

        private CourtPoint ActiveOrigin =>
            mode == GameModeKind.PercentBattle
                ? PercentBattleSpots.Get(ActiveSpotIndex).Origin
                : (mode == GameModeKind.Panoramic
                    ? panoramic.CurrentOrigin()
                    : (mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice || UsesNonDefaultRackSpot
                        ? ThreePointSpots.Get(ActiveSpotIndex).Origin
                        : settings.Origin));

        private double ActiveFlightSeconds =>
            (mode == GameModeKind.PercentBattle || mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice || mode == GameModeKind.Panoramic || UsesNonDefaultRackSpot
                ? ThreePointSpots.FlightSecondsFor(ActiveOrigin)
                : settings.FlightSeconds) * Math.Max(0.5, physicsProfile.FlightTimeMultiplier);

        public double CurrentIdealPower => ActiveIdealPower;
        public double CurrentSweetZone => settings.SweetZone * gearSweetMultiplier * ClutchFactor;

        private double ActiveIdealPower =>
            physicsProfile.EffectiveIdealPower(
                mode == GameModeKind.PercentBattle
                    ? PercentBattleSpots.Get(ActiveSpotIndex).IdealPower
                    : settings.IdealPower,
                0.5, false);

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

        /// <summary>
        /// M31-4 · UI-level pause that does not go through the lockstep command gate.
        /// TryApply() rejects any command whose tick != Tick, so a pause tap that lands between two
        /// Advance() calls (or while a shot is resolving) was silently dropped and the pause panel
        /// never opened. The pause button is a presentation control, not a gameplay command, so it
        /// switches the flag directly.
        /// </summary>
        public void SetPaused(bool value)
        {
            if (runId == 0 || finished) return;
            if (paused == value) return;
            paused = value;
            if (value) charging = false;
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

            if (mode != GameModeKind.FreePractice && mode != GameModeKind.PercentBattle && mode != GameModeKind.Panoramic && RemainingTicks > 0)
            {
                RemainingTicks--;
                if (RemainingTicks == 0 && charging) QueueRelease();
            }

            if (mode == GameModeKind.Panoramic && !PanoramicStationLocked)
                panoramic.Step(1.0 / TicksPerSecond);

            if (mode == GameModeKind.PercentBattle)
            {
                RefreshBattleSpots();
                if (!OpponentVisualDriven) AdvanceBattleOpponent();
                if (finished) return;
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
                        if (mode == GameModeKind.PercentBattle)
                        {
                            if (shot.Value >= 10) SuperStreak++;
                            else SuperStreak = 0;
                            CheckBattleSuperMilestones();
                        }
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

            if ((mode == GameModeKind.RackRushSpeed100 || mode == GameModeKind.PercentBattle) && Score >= Speed100Target)
            {
                Score = Math.Min(Score, BattleTarget);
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

            if (mode == GameModeKind.PercentBattle)
            {
                if (!held && pending == null && simTick >= nextPickup)
                {
                    AutoMoveBattleSpotIfNeeded();
                    if (IsBattleSpotAvailable(ActiveSpotIndex))
                    {
                        if (ActiveSpotIndex == 7) SuperStock = 0;
                        TakeBall();
                    }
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
            if (!held && pending == null && simTick >= nextPickup && RackStock > 0 && !PanoramicCallForBallDriven) TakeBall();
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
            PanoramicStationLocked = false;
            ActiveSpotIndex = mode == GameModeKind.ThreePointContest
                ? 0
                : (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100 ? preferredRackSpot : 2);
            OpponentScore = 0;
            OpponentSpotIndex = 4;
            SuperStock = 0;
            SuperStreak = 0;
            superSeenMe = 0;
            superSeenOpp = 0;
            for (int i = 0; i < 8; i++)
            {
                battleSpotStock[i] = i < 5 ? RackCapacity : (i < 7 ? 1 : 0);
                battleSpotReadyTick[i] = 0;
            }
            oppNextShotTick = difficulty switch
            {
                ShotDifficulty.Easy => 195,
                ShotDifficulty.Hard => 132,
                _ => 162
            };
            random = new ShotRandom(seed);
            oppRandom = new ShotRandom(seed ^ 0x9E3779B9u);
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
            if (!PanoramicCallForBallDriven) TakeBall();
        }

        private void TakeBall()
        {
            RackStock--;
            held = true;
            if (mode != GameModeKind.ThreePointContest && RackStock <= RackCapacity - 2 && refillAt == 0)
                refillAt = simTick + RefillTicks;
            Publish(RackRushEvent.BallReady, shotId, ActiveOrigin);
        }

        /// <summary>
        /// TT-07: serves the next panoramic ball on demand, mirroring the
        /// generic auto-serve conditions exactly (Panoramic mode, run live, no
        /// ball held, no release pending, pickup delay elapsed, stock left).
        /// The controller calls this once the teammate pass arrives; it returns
        /// false while the pickup delay has not elapsed, and the controller
        /// retries briefly. Outside Panoramic mode it always returns false.
        /// </summary>
        public bool ServePanoramicBall()
        {
            if (mode != GameModeKind.Panoramic || finished || held || pending != null || simTick < nextPickup || RackStock <= 0)
                return false;
            TakeBall();
            return true;
        }

        private bool NextShotIsMoneyBall => mode switch
        {
            GameModeKind.ThreePointContest => ActiveSpotIndex == ContestMoneyRack || (Attempts % RackCapacity) == (RackCapacity - 1),
            GameModeKind.PercentBattle => ActiveSpotIndex >= 5,
            GameModeKind.FreePractice => false,
            _ => (levelAttempts + 1) % 5 == 0
        };

        private void QueueRelease()
        {
            int worth = mode switch
            {
                GameModeKind.RackRushSpeed100 => NextShotIsMoneyBall ? 4 : 3,
                GameModeKind.PercentBattle => PercentBattleSpots.Get(ActiveSpotIndex).Points,
                GameModeKind.ThreePointContest => NextShotIsMoneyBall ? 2 : 1,
                GameModeKind.FreePractice => 1,
                _ => (NextShotIsMoneyBall ? 3 : 2) + (RemainingTicks <= 10 * TicksPerSecond ? 1 : 0)
            };
            if (mode == GameModeKind.PercentBattle)
                ConsumeBattleSpotOnRelease(ActiveSpotIndex);
            pending = new PendingRelease(simTick + ReleaseDelayTicks, Power, worth);
            held = charging = false;
        }

        private void ConsumeBattleSpotOnRelease(int idx)
        {
            if (idx < 5)
            {
                battleSpotStock[idx] = Math.Max(0, battleSpotStock[idx] - 1);
                if (battleSpotStock[idx] <= 0) battleSpotReadyTick[idx] = simTick + BattleReloadTicks;
            }
            else if (idx < 7)
            {
                battleSpotReadyTick[idx] = simTick + BattleReloadTicks;
            }
            else
            {
                SuperStock = 0;
            }
        }

        private void RefreshBattleSpots()
        {
            for (int i = 0; i < 5; i++)
            {
                if (battleSpotStock[i] <= 0 && simTick >= battleSpotReadyTick[i])
                {
                    battleSpotStock[i] = RackCapacity;
                    battleSpotReadyTick[i] = 0;
                }
            }
        }

        private void AutoMoveBattleSpotIfNeeded()
        {
            if (IsBattleSpotAvailable(ActiveSpotIndex)) return;
            var cur = PercentBattleSpots.Get(ActiveSpotIndex).Origin;
            int best = -1;
            double bestDist = double.MaxValue;
            for (int i = 0; i < PercentBattleSpots.All.Length; i++)
            {
                if (!IsBattleSpotAvailable(i)) continue;
                var o = PercentBattleSpots.All[i].Origin;
                double dx = o.x - cur.x, dz = o.z - cur.z;
                double d = Math.Sqrt(dx * dx + dz * dz) + (i == 7 ? -0.2 : 0.0);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best >= 0)
            {
                ActiveSpotIndex = best;
                RackStock = best < 5 ? battleSpotStock[best] : 1;
            }
        }

        private void CheckBattleSuperMilestones()
        {
            int me = Math.Min(Score, BattleTarget) / 10;
            int opp = Math.Min(OpponentScore, BattleTarget) / 10;
            if (me > superSeenMe) { superSeenMe = me; TryOpenSuperChance(); }
            if (opp > superSeenOpp) { superSeenOpp = opp; TryOpenSuperChance(); }
        }

        private void TryOpenSuperChance()
        {
            if (finished || SuperStock >= 1) return;
            if (SuperStreak >= SuperStreakMax)
            {
                SuperStreak = 0;
                return;
            }
            SuperStock = 1;
        }

        private void AdvanceBattleOpponent()
        {
            if (simTick < oppNextShotTick || finished) return;
            int interval = difficulty switch
            {
                ShotDifficulty.Easy => 195,
                ShotDifficulty.Hard => 132,
                _ => 162
            };
            oppNextShotTick = simTick + interval;

            int pts;
            double spotFactor;
            if (SuperStock > 0 && oppRandom.Roll() < 0.45)
            {
                SuperStock = 0;
                OpponentSpotIndex = 7;
                pts = 10;
                spotFactor = 0.34;
            }
            else if (oppRandom.Roll() < 0.22)
            {
                OpponentSpotIndex = oppRandom.Roll() < 0.5 ? 5 : 6;
                pts = 5;
                spotFactor = 0.64;
            }
            else
            {
                OpponentSpotIndex = (int)(oppRandom.Roll() * 5) % 5;
                pts = 3;
                spotFactor = 1.0;
            }

            double diffAi = difficulty switch
            {
                ShotDifficulty.Easy => -0.085,
                ShotDifficulty.Hard => 0.055,
                _ => 0.0
            };
            double baseProb = Math.Max(0.20, Math.Min(0.78, 0.36 + (95 - 85) * 0.02 + diffAi));
            if (oppRandom.Roll() < baseProb * spotFactor)
            {
                OpponentScore = Math.Min(BattleTarget, OpponentScore + pts);
                if (pts >= 10) SuperStreak++;
                else SuperStreak = 0;
                CheckBattleSuperMilestones();
                if (OpponentScore >= BattleTarget)
                    FinishSingleStageRun(passed: false);
            }
        }

        /// <summary>
        /// TT-05: the visual opponent claims the shared super chance when it starts a
        /// super-spot pass (web battleClaimSuperChance("opp") — claimed on pickup, not on
        /// the make). Returns false when no chance is open, so the controller re-picks.
        /// </summary>
        public bool TryClaimOpponentSuperChance()
        {
            if (mode != GameModeKind.PercentBattle || finished || SuperStock <= 0) return false;
            SuperStock = 0;
            return true;
        }

        /// <summary>
        /// TT-05: applies one visually resolved opponent shot. The make branch is the exact
        /// same scoring path as AdvanceBattleOpponent's (points, streak, milestones,
        /// finish at 100); a miss only records the spot, like the web's silent miss.
        /// </summary>
        public void ReportOpponentShotResult(int spotIndex, bool made)
        {
            if (mode != GameModeKind.PercentBattle || finished) return;
            OpponentSpotIndex = ((spotIndex % PercentBattleSpots.All.Length) + PercentBattleSpots.All.Length) % PercentBattleSpots.All.Length;
            if (!made) return;
            int pts = PercentBattleSpots.Get(OpponentSpotIndex).Points;
            OpponentScore = Math.Min(BattleTarget, OpponentScore + pts);
            if (pts >= 10) SuperStreak++;
            else SuperStreak = 0;
            CheckBattleSuperMilestones();
            if (OpponentScore >= BattleTarget)
                FinishSingleStageRun(passed: false);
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
            var idealPower = ActiveIdealPower;
            var powerError = (next.Power - idealPower) / Math.Max(.5, CurrentSweetZone);
            var origin = ActiveOrigin;
            var flightSeconds = ActiveFlightSeconds;
            var launch = launcher.Launch(origin, flightSeconds, powerError, lateral, noise, luck,
                difficulty, new ShotMeter(next.Power, idealPower));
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
                settings.IdealPower / Math.Max(1, settings.ChargeRate * gearChargeMultiplier) - PickupSeconds);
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
            Publish(RackRushEvent.LevelEnded, shotId, ActiveOrigin);
            if (final || !passed)
            {
                finished = true;
                Completed = final;
                Publish(RackRushEvent.RunEnded, shotId, ActiveOrigin);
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

        private static CourtPoint PositionAt(ActiveShot shot, double age) => shot.Ball.SampleAt(age).Position;

        private double SecondsSince(int start) => (simTick - start) / (double)TicksPerSecond;
        private static int TicksFor(double seconds) => (int)Math.Ceiling(seconds * TicksPerSecond);

        private readonly struct Level
        {
            public readonly int Seconds;
            public readonly double FeedSeconds;
            private readonly int easyTarget;
            private readonly int normalTarget;
            private readonly int hardTarget;

            public Level(int seconds, double feedSeconds, int easyTarget, int normalTarget, int hardTarget)
            {
                Seconds = seconds;
                FeedSeconds = feedSeconds;
                this.easyTarget = easyTarget;
                this.normalTarget = normalTarget;
                this.hardTarget = hardTarget;
            }

            public int TargetFor(ShotDifficulty value) => value switch
            {
                ShotDifficulty.Easy => easyTarget,
                ShotDifficulty.Hard => hardTarget,
                _ => normalTarget
            };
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
