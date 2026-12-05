using System;
using System.Collections.Generic;
using System.Linq;

namespace AiBA.Gameplay
{
    public enum ContestTournamentStage
    {
        None,
        Semifinal,
        AdvanceToFinal,
        Final,
        AdvanceToTiebreak,
        Tiebreak,
        Champion,
        RunnerUp,
        Eliminated
    }

    public readonly struct ContestOpponentResult
    {
        public readonly LegendRosterSpec Opponent;
        public readonly int Score;

        public ContestOpponentResult(LegendRosterSpec opponent, int score)
        {
            Opponent = opponent;
            Score = score;
        }
    }

    /// <summary>Deterministic 1:1 port of the frozen Web three-point tournament's AI scoring and bracket.</summary>
    public sealed class ContestTournamentSession
    {
        private readonly ShotDifficulty difficulty;
        private readonly uint seed;
        private ShotRandom random;

        public ContestTournamentStage Stage { get; private set; }
        public ContestOpponentResult[] SemifinalResults { get; private set; } = Array.Empty<ContestOpponentResult>();
        public int SemifinalPlayerScore { get; private set; }
        public int FinalPlayerScore { get; private set; }
        public int FinalOpponentScore { get; private set; }
        public LegendRosterSpec Finalist { get; private set; }
        public int TiebreakRound { get; private set; }
        public bool WonByThreeTiebreaks { get; private set; }
        public bool LastTiebreakPlayerMade { get; private set; }
        public bool LastTiebreakOpponentMade { get; private set; }
        public int TiebreakDeepSpotIndex { get; private set; } = 5;
        public bool IsTieBreakRound => Stage == ContestTournamentStage.Tiebreak;
        public bool IsActive => Stage != ContestTournamentStage.None && Stage != ContestTournamentStage.Champion &&
            Stage != ContestTournamentStage.RunnerUp && Stage != ContestTournamentStage.Eliminated;

        public ContestTournamentSession(uint seed, ShotDifficulty difficulty)
        {
            this.seed = seed;
            this.difficulty = difficulty;
        }

        public void Start(string playerId)
        {
            random = new ShotRandom(seed ^ 0x6A09E667u);
            var pool = LegendRosterCatalog.ClassicProcedural17.Concat(LegendRosterCatalog.CoverStars5)
                .Where(spec => !string.Equals(spec.Id, playerId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = (int)(random.Roll() * (i + 1));
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int opponentCount = random.Roll() < .5 ? 2 : 3;
            var results = new ContestOpponentResult[opponentCount];
            for (int i = 0; i < opponentCount; i++)
                results[i] = new ContestOpponentResult(pool[i], SimulateScore(pool[i].Rating));
            SemifinalResults = results;
            SemifinalPlayerScore = FinalPlayerScore = FinalOpponentScore = 0;
            Finalist = default;
            TiebreakRound = 0;
            WonByThreeTiebreaks = false;
            LastTiebreakPlayerMade = LastTiebreakOpponentMade = false;
            Stage = ContestTournamentStage.Semifinal;
        }

        public void CompleteRound(int playerScore)
        {
            playerScore = Math.Clamp(playerScore, 0, ClassicRackRush.ContestMaxPoints);
            switch (Stage)
            {
                case ContestTournamentStage.Semifinal:
                {
                    SemifinalPlayerScore = playerScore;
                    var rows = SemifinalResults
                        .Select(row => (Opponent: row.Opponent, Score: row.Score, Player: false))
                        .Append((Opponent: default(LegendRosterSpec), Score: playerScore, Player: true))
                        .OrderByDescending(row => row.Score)
                        .ThenByDescending(row => row.Player)
                        .ToArray();
                    int playerRank = Array.FindIndex(rows, row => row.Player);
                    if (playerRank >= 2)
                    {
                        Stage = ContestTournamentStage.Eliminated;
                        return;
                    }
                    var runner = rows.Take(2).FirstOrDefault(row => !row.Player);
                    Finalist = runner.Opponent;
                    Stage = ContestTournamentStage.AdvanceToFinal;
                    return;
                }
                case ContestTournamentStage.Final:
                    CompleteFinalRound(playerScore, SimulateScore(Finalist.Rating));
                    return;
                case ContestTournamentStage.Tiebreak:
                    ResolveTiebreak(playerScore > 0);
                    return;
                default:
                    throw new InvalidOperationException($"Cannot complete a contest round in stage {Stage}.");
            }
        }

        /// <summary>Applies the bracket result from two completed scorecards.</summary>
        public void CompleteFinalRound(int playerScore, int opponentScore)
        {
            if (Stage != ContestTournamentStage.Final)
                throw new InvalidOperationException($"Cannot complete a final in stage {Stage}.");
            FinalPlayerScore = Math.Clamp(playerScore, 0, ClassicRackRush.ContestMaxPoints);
            FinalOpponentScore = Math.Clamp(opponentScore, 0, ClassicRackRush.ContestMaxPoints);
            Stage = FinalPlayerScore > FinalOpponentScore ? ContestTournamentStage.Champion
                : FinalPlayerScore < FinalOpponentScore ? ContestTournamentStage.RunnerUp
                : ContestTournamentStage.AdvanceToTiebreak;
        }

        public bool AdvanceToNextRound()
        {
            if (Stage == ContestTournamentStage.AdvanceToFinal)
            {
                Stage = ContestTournamentStage.Final;
                return true;
            }
            if (Stage == ContestTournamentStage.AdvanceToTiebreak)
            {
                TiebreakRound++;
                TiebreakDeepSpotIndex = random.Roll() < .5 ? 5 : 6;
                Stage = ContestTournamentStage.Tiebreak;
                return true;
            }
            return false;
        }

        public void CompleteTiebreak(bool playerMade, bool opponentMade) => ResolveTiebreak(playerMade, opponentMade);

        public string ResultTitle => Stage switch
        {
            ContestTournamentStage.AdvanceToFinal => "半决赛 · 晋级决赛",
            ContestTournamentStage.AdvanceToTiebreak => "决赛平分 · 突然死亡",
            ContestTournamentStage.Champion => "三分大赛冠军",
            ContestTournamentStage.RunnerUp => "三分大赛亚军",
            ContestTournamentStage.Eliminated => "半决赛结束",
            _ => Stage == ContestTournamentStage.Final ? "决赛结束" : "半决赛结束"
        };

        public string ResultSummary
        {
            get
            {
                if (Stage == ContestTournamentStage.AdvanceToFinal)
                    return BuildSemifinalTable() + $"\n晋级决赛，对手：{Finalist.DisplayName} #{Finalist.JerseyNumber}";
                if (Stage == ContestTournamentStage.Eliminated)
                    return BuildSemifinalTable() + "\n半决赛前两名晋级。";
                if (Stage == ContestTournamentStage.AdvanceToTiebreak)
                    return TiebreakRound == 0
                        ? $"决赛 {FinalPlayerScore} : {FinalOpponentScore} 平分。\n各投一记深远三分，命中且对手失手即夺冠。"
                        : $"突然死亡第 {TiebreakRound} 轮仍平分（你 {(LastTiebreakPlayerMade ? "命中" : "未中")} · 对手 {(LastTiebreakOpponentMade ? "命中" : "未中")}）。\n下一轮仍各投一记深远三分。";
                if (Stage == ContestTournamentStage.Champion)
                    return WonByThreeTiebreaks
                        ? "三轮决胜仍未分胜负，按 Web 规则判定夺冠。"
                        : TiebreakRound > 0
                            ? $"决赛 {FinalPlayerScore} : {FinalOpponentScore} 平分。突然死亡第 {TiebreakRound} 轮你命中、对手未中，夺得冠军。"
                        : $"决赛 {FinalPlayerScore} : {FinalOpponentScore}，你赢得冠军。";
                if (Stage == ContestTournamentStage.RunnerUp)
                    return TiebreakRound > 0
                        ? $"决赛 {FinalPlayerScore} : {FinalOpponentScore} 平分。突然死亡第 {TiebreakRound} 轮你未中、对手命中。冠军：{Finalist.DisplayName}。"
                        : $"决赛 {FinalPlayerScore} : {FinalOpponentScore}，冠军：{Finalist.DisplayName}。";
                if (Stage == ContestTournamentStage.Tiebreak)
                    return $"决胜第 {TiebreakRound}/3 轮 · 深远球\n你 {SemifinalPlayerScore} · 决赛 {FinalPlayerScore}:{FinalOpponentScore}";
                if (Stage == ContestTournamentStage.Final)
                    return $"决赛 · 你 vs {Finalist.DisplayName} #{Finalist.JerseyNumber}\n半决赛 {SemifinalPlayerScore} 分";
                return $"半决赛 · 前 2 名晋级决赛 · {SemifinalResults.Length + 1} 人参赛";
            }
        }

        private string BuildSemifinalTable()
        {
            var rows = SemifinalResults.Select(row => (DisplayName: row.Opponent.DisplayName, Score: row.Score, Player: false))
                .Append((DisplayName: "你 (YOU)", Score: SemifinalPlayerScore, Player: true))
                .OrderByDescending(row => row.Score)
                .ThenByDescending(row => row.Player);
            int rank = 0;
            var lines = new List<string> { "半决赛排名：" };
            foreach (var row in rows) lines.Add($"{++rank}. {row.DisplayName} · {row.Score} 分{(rank <= 2 ? " · 晋级" : "")}");
            return string.Join("\n", lines);
        }

        private int SimulateScore(int rating)
        {
            double probability = Math.Clamp(.36 + (rating - 85) * .02 + DifficultyModifier, .2, .78);
            int moneyRack = new[] { 0, 2, 4 }[(int)(random.Roll() * 3)];
            int total = 0;
            for (int rack = 0; rack < 5; rack++)
            {
                for (int ball = 0; ball < 5; ball++)
                {
                    int worth = rack == moneyRack || ball == 4 ? 2 : 1;
                    if (random.Roll() < probability) total += worth;
                }
                if ((rack == 1 || rack == 2) && random.Roll() < probability * .82) total += 3;
            }
            return total;
        }

        private double DifficultyModifier => difficulty switch
        {
            ShotDifficulty.Easy => -.085,
            ShotDifficulty.Hard => .055,
            _ => 0
        };

        private void ResolveTiebreak(bool playerMade, bool? opponentMade = null)
        {
            bool aiMade = opponentMade ?? random.Roll() < Math.Clamp(.36 + (Finalist.Rating - 85) * .02 + DifficultyModifier, .2, .78) * .85;
            LastTiebreakPlayerMade = playerMade;
            LastTiebreakOpponentMade = aiMade;
            if (playerMade && !aiMade) Stage = ContestTournamentStage.Champion;
            else if (!playerMade && aiMade) Stage = ContestTournamentStage.RunnerUp;
            else if (TiebreakRound >= 3)
            {
                WonByThreeTiebreaks = true;
                Stage = ContestTournamentStage.Champion;
            }
            else Stage = ContestTournamentStage.AdvanceToTiebreak;
        }
    }
}
