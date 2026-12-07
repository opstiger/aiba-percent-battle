using System;
using System.Collections.Generic;

namespace AiBA.Gameplay
{
    /// <summary>
    /// Three-point contest tournament bracket (TT-04, Wave 2).
    /// Pure rules state machine: SemiFinal -> Final -> SuddenDeath.
    /// Locked 1:1 to frozen web v2.49.16 src/modes/contest.js and src/gameplay/shots.js buildSeq:
    /// 27 balls per round (5 racks x 5 balls + 2 deep balls), 70 seconds, money rack worth double,
    /// top 2 of the semifinal advance, a tied final goes to sudden death (one deep three each,
    /// up to 3 rounds; still tied after round 3, the player wins).
    /// This class owns no input, animation, audio or shooting: the caller drives each live round
    /// through ClassicRackRush (GameModeKind.ThreePointContest) using the sequence from
    /// BeginEntrantRound, and reports the result through RecordRoundResult. AI rounds are
    /// simulated in place by SimulateAiEntrantRound, mirroring Web simAI.
    /// All randomness flows from one seeded System.Random, so a tournament is reproducible
    /// from its seed.
    /// </summary>
    public enum TournamentStage
    {
        SemiFinal = 0,
        Final = 1,
        SuddenDeath = 2,
        Complete = 3
    }

    public enum TournamentOutcome
    {
        None = 0,
        Champion = 1,
        RunnerUp = 2,
        Eliminated = 3
    }

    public enum TournamentEvent
    {
        Unspecified = 0,
        TournamentStarted = 1,
        TurnOrderDrawn = 2,
        EntrantRoundStarted = 3,
        RoundCompleted = 4,
        BracketDecided = 5,
        FinalStarted = 6,
        FinalDecided = 7,
        SuddenDeathStarted = 8,
        SuddenDeathRoundResolved = 9,
        TournamentEnded = 10
    }

    /// <summary>
    /// One ball of the 27-ball contest sequence (Web buildSeq, src/gameplay/shots.js:121-132).
    /// Rack balls carry RackIndex 0-4 / BallIndex 0-4; deep balls carry DeepIndex 0-1 and -1 elsewhere.
    /// </summary>
    public readonly struct TournamentShotSpec
    {
        public readonly int SequenceIndex;
        public readonly int RackIndex;
        public readonly int BallIndex;
        public readonly int DeepIndex;
        public readonly int Points;
        public readonly bool IsMoneyBall;
        public readonly bool IsDeepBall;

        public TournamentShotSpec(int sequenceIndex, int rackIndex, int ballIndex, int deepIndex, int points, bool isMoneyBall, bool isDeepBall)
        {
            SequenceIndex = sequenceIndex;
            RackIndex = rackIndex;
            BallIndex = ballIndex;
            DeepIndex = deepIndex;
            Points = points;
            IsMoneyBall = isMoneyBall;
            IsDeepBall = isDeepBall;
        }
    }

    /// <summary>
    /// One tournament entrant. Exactly one entrant per tournament must have IsPlayer set.
    /// SkillRating mirrors the Web opponent rating (opponent.r, 0-100); it is stored, not
    /// interpreted: the caller maps it to a make probability (Web aiProb(r)) and passes that
    /// probability to the Simulate* methods, so this class never invents a rating curve.
    /// </summary>
    public readonly struct TournamentEntrant
    {
        public readonly string Name;
        public readonly bool IsPlayer;
        public readonly double SkillRating;

        public TournamentEntrant(string name, bool isPlayer, double skillRating)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Entrant name must not be empty.", nameof(name));
            if (skillRating < 0 || skillRating > 100 || !double.IsFinite(skillRating))
                throw new ArgumentOutOfRangeException(nameof(skillRating), "Skill rating must be between 0 and 100.");
            Name = name;
            IsPlayer = isPlayer;
            SkillRating = skillRating;
        }
    }

    /// <summary>
    /// Result of one entrant's 27-ball round. RackPoints (5 rack subtotals) and DeepPoints
    /// (2 deep-ball points) are the Web simAI event breakdown; they may be null for a live
    /// player round recorded from the shooter, which reports totals only.
    /// </summary>
    public readonly struct TournamentRoundResult
    {
        public readonly int EntrantIndex;
        public readonly TournamentStage Stage;
        public readonly int Score;
        public readonly int Makes;
        public readonly int MoneyMakes;
        public readonly int DeepMakes;
        public readonly int[] RackPoints;
        public readonly int[] DeepPoints;

        public TournamentRoundResult(int entrantIndex, TournamentStage stage, int score, int makes, int moneyMakes, int deepMakes, int[] rackPoints, int[] deepPoints)
        {
            if (entrantIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(entrantIndex), "Entrant index must not be negative.");
            if (score < 0 || score > ThreePointTournamentBracket.MaxScore)
                throw new ArgumentOutOfRangeException(nameof(score), "Round score must be between 0 and the 27-ball maximum of 40.");
            if (makes < 0 || makes > ThreePointTournamentBracket.TotalBalls)
                throw new ArgumentOutOfRangeException(nameof(makes), "Makes must be between 0 and 27.");
            if (moneyMakes < 0 || moneyMakes > 9)
                throw new ArgumentOutOfRangeException(nameof(moneyMakes), "Money makes must be between 0 and 9.");
            if (deepMakes < 0 || deepMakes > ThreePointTournamentBracket.DeepBallCount)
                throw new ArgumentOutOfRangeException(nameof(deepMakes), "Deep makes must be between 0 and 2.");
            EntrantIndex = entrantIndex;
            Stage = stage;
            Score = score;
            Makes = makes;
            MoneyMakes = moneyMakes;
            DeepMakes = deepMakes;
            RackPoints = rackPoints;
            DeepPoints = deepPoints;
        }
    }

    /// <summary>One row of the semifinal board (Web showBracket): Rank is 1-based.</summary>
    public readonly struct TournamentStanding
    {
        public readonly int EntrantIndex;
        public readonly int Rank;
        public readonly int Score;
        public readonly bool Advanced;

        public TournamentStanding(int entrantIndex, int rank, int score, bool advanced)
        {
            EntrantIndex = entrantIndex;
            Rank = rank;
            Score = score;
            Advanced = advanced;
        }
    }

    /// <summary>
    /// Bracket notice, same contract shape as ClassicRackRush.Notices: an append-only,
    /// sequence-numbered log the HUD / settlement code polls. A push event carrying the same
    /// notice is raised alongside for subscribers that prefer it.
    /// </summary>
    public readonly struct TournamentNotice
    {
        public readonly long Sequence;
        public readonly TournamentEvent Kind;
        public readonly TournamentStage Stage;
        public readonly int EntrantIndex;
        public readonly int Score;
        public readonly int SuddenDeathRound;

        public TournamentNotice(long sequence, TournamentEvent kind, TournamentStage stage, int entrantIndex, int score, int suddenDeathRound)
        {
            Sequence = sequence;
            Kind = kind;
            Stage = stage;
            EntrantIndex = entrantIndex;
            Score = score;
            SuddenDeathRound = suddenDeathRound;
        }
    }

    /// <summary>Live-round setup handed to the shooter for the current entrant's turn.</summary>
    public readonly struct TournamentRoundConfig
    {
        public readonly int EntrantIndex;
        public readonly TournamentStage Stage;
        public readonly int MoneyRackIndex;
        public readonly TournamentShotSpec[] Sequence;
        public readonly int RoundSeconds;

        public TournamentRoundConfig(int entrantIndex, TournamentStage stage, int moneyRackIndex, TournamentShotSpec[] sequence, int roundSeconds)
        {
            EntrantIndex = entrantIndex;
            Stage = stage;
            MoneyRackIndex = moneyRackIndex;
            Sequence = sequence;
            RoundSeconds = roundSeconds;
        }
    }

    public sealed class ThreePointTournamentBracket
    {
        // ---- Web-locked constants (frozen v2.49.16) ----
        /// <summary>Round clock, seconds (contest.js G.timer = 70; ClassicRackRush.ContestSeconds).</summary>
        public const int RoundSeconds = 70;
        public const int RackCount = 5;
        public const int BallsPerRack = 5;
        public const int DeepBallCount = 2;
        /// <summary>5 racks x 5 balls + 2 deep balls (buildSeq).</summary>
        public const int TotalBalls = RackCount * BallsPerRack + DeepBallCount;
        /// <summary>Best possible round: money rack 10 + four racks x 6 + two deep balls x 3.</summary>
        public const int MaxScore = 40;
        public const int RegularBallPoints = 1;
        public const int MoneyBallPoints = 2;
        public const int DeepBallPoints = 3;
        /// <summary>Contest lets the player pick up to 3 opponents (opponent-select.js).</summary>
        public const int MaxOpponents = 3;
        /// <summary>Top 2 of the semifinal advance (contest.js showBracket: myRank &lt; 2).</summary>
        public const int FinalistCount = 2;
        /// <summary>Sudden-death cap (contest.js tiebreakResolve: tiebreakN &gt;= 3, player wins).</summary>
        public const int MaxSuddenDeathRounds = 3;
        /// <summary>AI deep-ball make factor (simAI: probability * .82).</summary>
        public const double DeepBallAiProbabilityFactor = 0.82;
        /// <summary>AI sudden-death make factor (tiebreakResolve: aiProb(r) * .85).</summary>
        public const double SuddenDeathAiProbabilityFactor = 0.85;

        public GameModeKind Mode => GameModeKind.ThreePointContest;

        public event Action<TournamentNotice> NoticePublished;

        private readonly Random random;
        private readonly List<TournamentNotice> notices = new List<TournamentNotice>();
        private readonly List<int> turnOrder = new List<int>();
        private TournamentEntrant[] entrants = Array.Empty<TournamentEntrant>();
        private int[] semiScores = Array.Empty<int>();
        private int[] finalScores = Array.Empty<int>();
        private bool[] semiRecorded = Array.Empty<bool>();
        private bool[] finalRecorded = Array.Empty<bool>();
        private long lastNoticeSequence;
        private int playerIndex = -1;
        private int finalistIndex = -1;
        private int turnPointer;
        private int currentRoundEntrant = -1;
        private bool roundInProgress;
        private TournamentStanding[] standings = Array.Empty<TournamentStanding>();

        public TournamentStage Stage { get; private set; } = TournamentStage.Complete;
        public TournamentOutcome Outcome { get; private set; } = TournamentOutcome.None;
        public int PlayerIndex => playerIndex;
        public int FinalistIndex => finalistIndex;
        public TournamentEntrant Finalist => finalistIndex >= 0 ? entrants[finalistIndex] : default;
        public IReadOnlyList<int> TurnOrder => turnOrder;
        public int CurrentEntrantIndex => turnPointer < turnOrder.Count ? turnOrder[turnPointer] : -1;
        public bool IsRoundInProgress => roundInProgress;
        public int SuddenDeathRound { get; private set; }
        public int SuddenDeathDeepIndex { get; private set; } = -1;
        /// <summary>True when the title was decided by the 3rd tied sudden-death round (Web: "鏖战三轮 险胜!").</summary>
        public bool WonBySuddenDeathMarathon { get; private set; }
        public IReadOnlyList<TournamentNotice> Notices => notices;
        public IReadOnlyList<TournamentStanding> Standings => standings;

        public ThreePointTournamentBracket(uint seed)
        {
            random = new Random(unchecked((int)seed));
        }

        /// <summary>
        /// Builds the 27-ball round sequence for a money rack (Web buildSeq, shots.js:121-132).
        /// Racks shoot in order 0-4; deep ball 0 follows rack 1, deep ball 1 follows rack 2.
        /// Money balls are every ball of the money rack plus the 5th ball of every other rack.
        /// </summary>
        public static TournamentShotSpec[] BuildRoundSequence(int moneyRackIndex)
        {
            if (moneyRackIndex < 0 || moneyRackIndex >= RackCount)
                throw new ArgumentOutOfRangeException(nameof(moneyRackIndex), "Money rack must be one of the five racks (0-4).");
            var sequence = new TournamentShotSpec[TotalBalls];
            int index = 0;
            for (int rack = 0; rack < RackCount; rack++)
            {
                for (int ball = 0; ball < BallsPerRack; ball++)
                {
                    bool money = rack == moneyRackIndex || ball == BallsPerRack - 1;
                    sequence[index] = new TournamentShotSpec(index, rack, ball, -1, money ? MoneyBallPoints : RegularBallPoints, money, false);
                    index++;
                }
                if (rack == 1)
                {
                    sequence[index] = new TournamentShotSpec(index, -1, -1, 0, DeepBallPoints, false, true);
                    index++;
                }
                if (rack == 2)
                {
                    sequence[index] = new TournamentShotSpec(index, -1, -1, 1, DeepBallPoints, false, true);
                    index++;
                }
            }
            return sequence;
        }

        /// <summary>Player money rack: uniform 0-4 (contest.js startRound: (seededRandom() * 5) | 0).</summary>
        public int RollMoneyRack() => random.Next(RackCount);

        /// <summary>AI money rack (simAI: money = [0, 2, 4][random * 3]).</summary>
        public int RollAiMoneyRack()
        {
            int[] choices = { 0, 2, 4 };
            return choices[random.Next(choices.Length)];
        }

        /// <summary>
        /// Simulates one AI entrant's round, mirroring Web simAI: 5 racks x 5 balls, a ball is
        /// worth 2 when it is on the money rack or is the 5th ball of its rack, otherwise 1;
        /// a deep ball after racks 1 and 2 is worth 3 and falls when rand &lt; p * 0.82.
        /// Returns the round result including the per-rack breakdown (Web simAI events).
        /// </summary>
        public static TournamentRoundResult SimulateAiRound(int entrantIndex, TournamentStage stage, double makeProbability, int moneyRackIndex, Random rng)
        {
            if (entrantIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(entrantIndex), "Entrant index must not be negative.");
            if (stage != TournamentStage.SemiFinal && stage != TournamentStage.Final)
                throw new ArgumentException("AI rounds are only simulated in the semifinal or the final.", nameof(stage));
            if (makeProbability < 0 || makeProbability > 1 || !double.IsFinite(makeProbability))
                throw new ArgumentOutOfRangeException(nameof(makeProbability), "Make probability must be between 0 and 1.");
            if (moneyRackIndex < 0 || moneyRackIndex >= RackCount)
                throw new ArgumentOutOfRangeException(nameof(moneyRackIndex), "Money rack must be one of the five racks (0-4).");
            if (rng == null)
                throw new ArgumentNullException(nameof(rng));

            int total = 0, makes = 0, moneyMakes = 0, deepMakes = 0;
            var rackPoints = new int[RackCount];
            var deepPoints = new int[DeepBallCount];
            for (int rack = 0; rack < RackCount; rack++)
            {
                int points = 0;
                for (int ball = 0; ball < BallsPerRack; ball++)
                {
                    bool money = rack == moneyRackIndex || ball == BallsPerRack - 1;
                    int value = money ? MoneyBallPoints : RegularBallPoints;
                    if (rng.NextDouble() < makeProbability)
                    {
                        points += value;
                        makes++;
                        if (money) moneyMakes++;
                    }
                }
                rackPoints[rack] = points;
                total += points;
                if (rack == 1 || rack == 2)
                {
                    int deep = rng.NextDouble() < makeProbability * DeepBallAiProbabilityFactor ? DeepBallPoints : 0;
                    deepPoints[rack == 1 ? 0 : 1] = deep;
                    if (deep > 0)
                    {
                        total += deep;
                        makes++;
                        deepMakes++;
                    }
                }
            }
            return new TournamentRoundResult(entrantIndex, stage, total, makes, moneyMakes, deepMakes, rackPoints, deepPoints);
        }

        /// <summary>
        /// Starts a tournament. Entrants must be the player plus 1-3 opponents (Web: up to 3
        /// picked, empty slots filled at random), exactly one of them flagged IsPlayer.
        /// Draws the semifinal shooting order (contest.js beginStage shuffles the lineup).
        /// Returns the semifinal turn order as entrant indices.
        /// </summary>
        public IReadOnlyList<int> BeginTournament(IReadOnlyList<TournamentEntrant> entrants)
        {
            if (entrants == null)
                throw new ArgumentNullException(nameof(entrants));
            if (entrants.Count < 2 || entrants.Count > 1 + MaxOpponents)
                throw new ArgumentException("A contest needs the player plus 1 to 3 opponents.", nameof(entrants));
            int foundPlayer = -1;
            int playerCount = 0;
            for (int i = 0; i < entrants.Count; i++)
            {
                if (entrants[i].IsPlayer)
                {
                    playerCount++;
                    foundPlayer = i;
                }
            }
            if (playerCount != 1)
                throw new ArgumentException("Exactly one entrant must be the player.", nameof(entrants));

            this.entrants = new TournamentEntrant[entrants.Count];
            for (int i = 0; i < entrants.Count; i++) this.entrants[i] = entrants[i];
            playerIndex = foundPlayer;
            semiScores = new int[entrants.Count];
            finalScores = new int[entrants.Count];
            semiRecorded = new bool[entrants.Count];
            finalRecorded = new bool[entrants.Count];
            standings = Array.Empty<TournamentStanding>();
            finalistIndex = -1;
            turnPointer = 0;
            currentRoundEntrant = -1;
            roundInProgress = false;
            SuddenDeathRound = 0;
            SuddenDeathDeepIndex = -1;
            WonBySuddenDeathMarathon = false;
            Outcome = TournamentOutcome.None;
            notices.Clear();
            lastNoticeSequence = 0;
            Stage = TournamentStage.SemiFinal;

            DrawTurnOrder();
            Publish(TournamentEvent.TournamentStarted, playerIndex, 0);
            Publish(TournamentEvent.TurnOrderDrawn, CurrentEntrantIndex, 0);
            return TurnOrder;
        }

        /// <summary>
        /// Starts the current entrant's live round: rolls the money rack (uniform 0-4) and
        /// builds the 27-ball sequence for the shooter. Call RecordRoundResult when the round ends.
        /// </summary>
        public TournamentRoundConfig BeginEntrantRound()
        {
            if (Stage != TournamentStage.SemiFinal && Stage != TournamentStage.Final)
                throw new InvalidOperationException("Rounds are only played in the semifinal or the final.");
            if (roundInProgress)
                throw new InvalidOperationException("A round is already in progress.");
            if (CurrentEntrantIndex < 0)
                throw new InvalidOperationException("Every entrant in this stage has already played.");

            currentRoundEntrant = CurrentEntrantIndex;
            int moneyRack = RollMoneyRack();
            roundInProgress = true;
            var sequence = BuildRoundSequence(moneyRack);
            Publish(TournamentEvent.EntrantRoundStarted, currentRoundEntrant, 0);
            return new TournamentRoundConfig(currentRoundEntrant, Stage, moneyRack, sequence, RoundSeconds);
        }

        /// <summary>
        /// Simulates the current AI entrant's round (Web simAI) and records it in one step.
        /// The caller supplies the make probability (Web aiProb(opponent.r)); the money rack
        /// is drawn from {0, 2, 4} exactly like simAI.
        /// </summary>
        public TournamentRoundResult SimulateAiEntrantRound(double makeProbability)
        {
            if (Stage != TournamentStage.SemiFinal && Stage != TournamentStage.Final)
                throw new InvalidOperationException("Rounds are only played in the semifinal or the final.");
            if (roundInProgress)
                throw new InvalidOperationException("A live round is already in progress.");
            int entrantIndex = CurrentEntrantIndex;
            if (entrantIndex < 0)
                throw new InvalidOperationException("Every entrant in this stage has already played.");
            if (entrants[entrantIndex].IsPlayer)
                throw new InvalidOperationException("The player's round must be played live, not simulated.");

            int moneyRack = RollAiMoneyRack();
            var result = SimulateAiRound(entrantIndex, Stage, makeProbability, moneyRack, random);
            RecordResult(result);
            return result;
        }

        /// <summary>Records a live round result for the current entrant and advances the order.</summary>
        public void RecordRoundResult(TournamentRoundResult result)
        {
            if (Stage != TournamentStage.SemiFinal && Stage != TournamentStage.Final)
                throw new InvalidOperationException("Rounds are only recorded in the semifinal or the final.");
            if (!roundInProgress || result.EntrantIndex != currentRoundEntrant || result.Stage != Stage)
                throw new InvalidOperationException("The result does not match the round in progress.");
            roundInProgress = false;
            currentRoundEntrant = -1;
            RecordResult(result);
        }

        private void RecordResult(TournamentRoundResult result)
        {
            if (Stage == TournamentStage.SemiFinal)
            {
                semiScores[result.EntrantIndex] = result.Score;
                semiRecorded[result.EntrantIndex] = true;
            }
            else
            {
                finalScores[result.EntrantIndex] = result.Score;
                finalRecorded[result.EntrantIndex] = true;
            }
            Publish(TournamentEvent.RoundCompleted, result.EntrantIndex, result.Score);
            turnPointer++;
            if (turnPointer >= turnOrder.Count)
                ResolveStage();
        }

        private void ResolveStage()
        {
            if (Stage == TournamentStage.SemiFinal)
            {
                standings = ComputeStandings();
                Publish(TournamentEvent.BracketDecided, playerIndex, semiScores[playerIndex]);
                TournamentStanding mine = default;
                foreach (var standing in standings)
                {
                    if (standing.EntrantIndex == playerIndex) mine = standing;
                    else if (standing.Advanced) finalistIndex = standing.EntrantIndex;
                }
                if (!mine.Advanced)
                {
                    Outcome = TournamentOutcome.Eliminated;
                    Stage = TournamentStage.Complete;
                    Publish(TournamentEvent.TournamentEnded, playerIndex, semiScores[playerIndex]);
                }
                return;
            }

            Publish(TournamentEvent.FinalDecided, playerIndex, finalScores[playerIndex]);
            int mineScore = finalScores[playerIndex];
            int theirScore = finalScores[finalistIndex];
            if (mineScore > theirScore)
            {
                Outcome = TournamentOutcome.Champion;
                FinishTournament();
            }
            else if (mineScore < theirScore)
            {
                Outcome = TournamentOutcome.RunnerUp;
                FinishTournament();
            }
            else
            {
                Stage = TournamentStage.SuddenDeath;
                SuddenDeathRound = 0;
                SuddenDeathDeepIndex = -1;
                Publish(TournamentEvent.SuddenDeathStarted, playerIndex, mineScore);
            }
        }

        private TournamentStanding[] ComputeStandings()
        {
            var order = new List<int>();
            for (int i = 0; i < entrants.Length; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int byScore = semiScores[b].CompareTo(semiScores[a]);
                if (byScore != 0) return byScore;
                // Web showBracket: equal scores put the player first (b.s - a.s || (a.me ? -1 : 1)).
                if (entrants[a].IsPlayer != entrants[b].IsPlayer) return entrants[a].IsPlayer ? -1 : 1;
                return a.CompareTo(b);
            });
            var result = new TournamentStanding[order.Count];
            for (int i = 0; i < order.Count; i++)
                result[i] = new TournamentStanding(order[i], i + 1, semiScores[order[i]], i < FinalistCount);
            return result;
        }

        /// <summary>
        /// Starts the final (contest.js goFinal / beginFinal): only the player and the other
        /// semifinal top-2 entrant play, shooting order redrawn, final scores reset.
        /// </summary>
        public IReadOnlyList<int> BeginFinal()
        {
            if (Stage != TournamentStage.SemiFinal || standings.Length == 0)
                throw new InvalidOperationException("The semifinal bracket must be decided before the final.");
            if (Outcome == TournamentOutcome.Eliminated || finalistIndex < 0)
                throw new InvalidOperationException("The player did not advance to the final.");
            if (roundInProgress)
                throw new InvalidOperationException("A round is still in progress.");

            Stage = TournamentStage.Final;
            for (int i = 0; i < finalScores.Length; i++)
            {
                finalScores[i] = 0;
                finalRecorded[i] = false;
            }
            turnPointer = 0;
            currentRoundEntrant = -1;
            turnOrder.Clear();
            turnOrder.Add(playerIndex);
            turnOrder.Add(finalistIndex);
            Shuffle(turnOrder);
            Publish(TournamentEvent.FinalStarted, playerIndex, 0);
            Publish(TournamentEvent.TurnOrderDrawn, CurrentEntrantIndex, 0);
            return TurnOrder;
        }

        /// <summary>
        /// Starts one sudden-death round (contest.js doTiebreak): one deep three each, player
        /// first. Returns the deep spot index (0/1) the player shoots from. Resolve with
        /// ResolveSuddenDeathRound; the AI half uses SimulateSuddenDeathAiMake.
        /// </summary>
        public int BeginSuddenDeathRound()
        {
            if (Stage != TournamentStage.SuddenDeath)
                throw new InvalidOperationException("Sudden death only follows a tied final.");
            if (SuddenDeathRound >= MaxSuddenDeathRounds)
                throw new InvalidOperationException("Sudden death is already decided.");
            SuddenDeathRound++;
            SuddenDeathDeepIndex = random.Next(DeepBallCount);
            return SuddenDeathDeepIndex;
        }

        /// <summary>AI sudden-death make roll (tiebreakResolve: rand &lt; aiProb(r) * .85).</summary>
        public bool SimulateSuddenDeathAiMake(double makeProbability)
        {
            if (makeProbability < 0 || makeProbability > 1 || !double.IsFinite(makeProbability))
                throw new ArgumentOutOfRangeException(nameof(makeProbability), "Make probability must be between 0 and 1.");
            return random.NextDouble() < makeProbability * SuddenDeathAiProbabilityFactor;
        }

        /// <summary>
        /// Resolves one sudden-death round (contest.js tiebreakResolve). Player makes and AI
        /// misses: champion. Player misses and AI makes: runner-up. Both the same: another
        /// round, except after the 3rd tied round the player wins ("鏖战三轮 险胜!").
        /// </summary>
        public void ResolveSuddenDeathRound(bool playerMade, bool aiMade)
        {
            if (Stage != TournamentStage.SuddenDeath)
                throw new InvalidOperationException("Sudden death only follows a tied final.");
            if (SuddenDeathRound < 1 || SuddenDeathRound > MaxSuddenDeathRounds)
                throw new InvalidOperationException("Begin a sudden-death round before resolving it.");

            Publish(TournamentEvent.SuddenDeathRoundResolved, playerIndex, finalScores[playerIndex]);
            if (playerMade && !aiMade)
            {
                Outcome = TournamentOutcome.Champion;
                FinishTournament();
            }
            else if (!playerMade && aiMade)
            {
                Outcome = TournamentOutcome.RunnerUp;
                FinishTournament();
            }
            else if (SuddenDeathRound >= MaxSuddenDeathRounds)
            {
                WonBySuddenDeathMarathon = true;
                Outcome = TournamentOutcome.Champion;
                FinishTournament();
            }
            // Otherwise the caller starts the next round with BeginSuddenDeathRound.
        }

        private void FinishTournament()
        {
            Stage = TournamentStage.Complete;
            SuddenDeathDeepIndex = -1;
            Publish(TournamentEvent.TournamentEnded, playerIndex, finalScores[playerIndex]);
        }

        /// <summary>Score of an entrant in a stage (0 before the entrant has played).</summary>
        public int ScoreOf(int entrantIndex, TournamentStage stage)
        {
            if (entrantIndex < 0 || entrantIndex >= entrants.Length)
                throw new ArgumentOutOfRangeException(nameof(entrantIndex), "Unknown entrant.");
            return stage == TournamentStage.SemiFinal ? semiScores[entrantIndex]
                : stage == TournamentStage.Final ? finalScores[entrantIndex] : 0;
        }

        /// <summary>Whether an entrant has a recorded score in a stage (HUD shows a dash until then).</summary>
        public bool HasRecordedScore(int entrantIndex, TournamentStage stage)
        {
            if (entrantIndex < 0 || entrantIndex >= entrants.Length)
                throw new ArgumentOutOfRangeException(nameof(entrantIndex), "Unknown entrant.");
            return stage == TournamentStage.SemiFinal ? semiRecorded[entrantIndex]
                : stage == TournamentStage.Final ? finalRecorded[entrantIndex] : false;
        }

        private void DrawTurnOrder()
        {
            turnOrder.Clear();
            for (int i = 0; i < entrants.Length; i++) turnOrder.Add(i);
            Shuffle(turnOrder);
            turnPointer = 0;
        }

        private void Shuffle(List<int> order)
        {
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int temp = order[i];
                order[i] = order[j];
                order[j] = temp;
            }
        }

        private void Publish(TournamentEvent kind, int entrantIndex, int score)
        {
            var notice = new TournamentNotice(++lastNoticeSequence, kind, Stage, entrantIndex, score, SuddenDeathRound);
            notices.Add(notice);
            NoticePublished?.Invoke(notice);
        }
    }
}
