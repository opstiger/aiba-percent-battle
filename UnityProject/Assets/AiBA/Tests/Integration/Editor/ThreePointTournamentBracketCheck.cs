// TT-04 EditMode check: ThreePointTournamentBracket + AiBALocalization.
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Headless editor check; no scene or device is required. Follows the repo's
// existing check convention (static Run() + Require, same as ClassicRackRushCheck
// / LastShotRulesCheck): this project has no NUnit tests, so these checks are
// plain static entry points run from the editor, not [Test] methods.
//
// The bracket is a pure rules state machine (no UnityEngine dependency), so
// every path is exercised directly, including the seeded Random: all scenarios
// below are deterministic and do not depend on any particular shuffle order
// (the current entrant is always read from CurrentEntrantIndex).
//
// Locked against frozen web v2.49.16: contest.js (stage flow, showBracket,
// goFinal, tiebreakResolve, simAI) + shots.js buildSeq (27 balls, deep balls
// at sequence 10 / 16, max 40). AI make probabilities are inputs, never
// invented here: Web aiProb(r) is still unported (see TT-04 REPORT §5.2).
using System;
using System.Collections.Generic;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;
using Random = System.Random;

namespace AiBA.Tests.Integration
{
    public static class ThreePointTournamentBracketCheck
    {
        public static void Run()
        {
            VerifyConstants();
            VerifyBuildRoundSequence();
            VerifySimulateAiRound();
            VerifyMoneyRackRolls();
            VerifyFullTournamentChampion();
            VerifyPlayerEliminated();
            VerifyTiedFinalSuddenDeath();
            VerifySuddenDeathMarathon();
            VerifySuddenDeathRunnerUp();
            VerifyGuardRails();
            VerifyLocalizationKeys();
            Debug.Log("[AiBA][TT-04] PASS ThreePointTournamentBracket + AiBALocalization: 27-ball sequence, semifinal/final/sudden-death flow, 55-key bilingual catalog");
        }

        // ---- Web-locked constants ----

        private static void VerifyConstants()
        {
            Require(ThreePointTournamentBracket.TotalBalls == 27, "27 balls per round (5 racks x 5 + 2 deep)");
            Require(ThreePointTournamentBracket.MaxScore == 40, "max round score is 40");
            Require(ThreePointTournamentBracket.RoundSeconds == 70, "round clock is 70 seconds");
            Require(ThreePointTournamentBracket.RackCount == 5, "5 racks");
            Require(ThreePointTournamentBracket.BallsPerRack == 5, "5 balls per rack");
            Require(ThreePointTournamentBracket.DeepBallCount == 2, "2 deep balls");
            Require(ThreePointTournamentBracket.RegularBallPoints == 1, "regular ball is 1 point");
            Require(ThreePointTournamentBracket.MoneyBallPoints == 2, "money ball is 2 points");
            Require(ThreePointTournamentBracket.DeepBallPoints == 3, "deep ball is 3 points");
            Require(ThreePointTournamentBracket.FinalistCount == 2, "top 2 advance from the semifinal");
            Require(ThreePointTournamentBracket.MaxSuddenDeathRounds == 3, "sudden death caps at 3 rounds");
            Require(ThreePointTournamentBracket.MaxOpponents == 3, "at most 3 opponents");
            Require(Math.Abs(ThreePointTournamentBracket.DeepBallAiProbabilityFactor - 0.82) < 0.0001, "AI deep-ball factor is 0.82");
            Require(Math.Abs(ThreePointTournamentBracket.SuddenDeathAiProbabilityFactor - 0.85) < 0.0001, "AI sudden-death factor is 0.85");
        }

        // ---- 27-ball sequence (shots.js buildSeq) ----

        private static void VerifyBuildRoundSequence()
        {
            var sequence = ThreePointTournamentBracket.BuildRoundSequence(2);
            Require(sequence.Length == 27, "sequence has 27 balls");
            int totalPoints = 0;
            int moneyCount = 0;
            int deepCount = 0;
            for (int i = 0; i < sequence.Length; i++)
            {
                var ball = sequence[i];
                Require(ball.SequenceIndex == i, "ball " + i + " carries its own sequence index");
                totalPoints += ball.Points;
                if (ball.IsMoneyBall) moneyCount++;
                if (ball.IsDeepBall) deepCount++;
            }
            Require(totalPoints == 40, "all-make round scores 40");
            Require(moneyCount == 9, "9 money balls (whole money rack + 5th ball of every other rack)");
            Require(deepCount == 2, "2 deep balls");

            var deep0 = sequence[10];
            Require(deep0.IsDeepBall && deep0.DeepIndex == 0 && deep0.Points == 3, "deep ball 0 sits at sequence index 10");
            Require(deep0.RackIndex == -1 && deep0.BallIndex == -1, "deep ball 0 carries no rack/ball index");
            var deep1 = sequence[16];
            Require(deep1.IsDeepBall && deep1.DeepIndex == 1 && deep1.Points == 3, "deep ball 1 sits at sequence index 16");

            for (int rack = 0; rack < 5; rack++)
            {
                for (int ball = 0; ball < 5; ball++)
                {
                    int index = rack * 5 + ball + (rack > 1 ? 1 : 0) + (rack > 2 ? 1 : 0);
                    var spec = sequence[index];
                    Require(spec.RackIndex == rack && spec.BallIndex == ball, "rack " + rack + " ball " + ball + " is at sequence " + index);
                    bool money = rack == 2 || ball == 4;
                    Require(spec.IsMoneyBall == money, "rack " + rack + " ball " + ball + " money flag follows the money rack + 5th ball rule");
                    Require(spec.Points == (money ? 2 : 1), "rack " + rack + " ball " + ball + " is worth " + (money ? 2 : 1));
                }
            }

            var rack0Money = ThreePointTournamentBracket.BuildRoundSequence(0);
            for (int ball = 0; ball < 5; ball++)
                Require(rack0Money[ball].IsMoneyBall, "money rack 0 makes its whole rack money balls");
            Require(rack0Money[9].IsMoneyBall, "5th ball of rack 1 is a money ball even when the money rack is 0");
            Require(!rack0Money[5].IsMoneyBall, "1st ball of rack 1 is regular when the money rack is 0");

            RequireThrows<ArgumentOutOfRangeException>(() => ThreePointTournamentBracket.BuildRoundSequence(-1), "money rack -1 is rejected");
            RequireThrows<ArgumentOutOfRangeException>(() => ThreePointTournamentBracket.BuildRoundSequence(5), "money rack 5 is rejected");
        }

        // ---- AI round simulation (contest.js simAI) ----

        private static void VerifySimulateAiRound()
        {
            // p = 1.0: every rack ball makes (25 balls, money rack 10 + others 6);
            // deep balls make on rand < 0.82, so only their sum is asserted, not the count.
            var perfect = ThreePointTournamentBracket.SimulateAiRound(1, TournamentStage.SemiFinal, 1.0, 2, new Random(99));
            Require(perfect.RackPoints[2] == 10, "p=1.0 money rack scores 10");
            Require(perfect.RackPoints[0] == 6 && perfect.RackPoints[1] == 6 && perfect.RackPoints[3] == 6 && perfect.RackPoints[4] == 6, "p=1.0 other racks score 6");
            Require(perfect.MoneyMakes == 9, "p=1.0 makes all 9 money balls");
            Require(perfect.Makes == 25 + perfect.DeepMakes, "p=1.0 makes all 25 rack balls plus deep makes");
            Require(perfect.Score == 34 + 3 * perfect.DeepMakes, "p=1.0 score is 34 plus deep balls");
            Require(perfect.DeepPoints[0] + perfect.DeepPoints[1] == 3 * perfect.DeepMakes, "deep points match deep makes");

            var blank = ThreePointTournamentBracket.SimulateAiRound(2, TournamentStage.Final, 0.0, 0, new Random(5));
            Require(blank.Score == 0 && blank.Makes == 0 && blank.MoneyMakes == 0 && blank.DeepMakes == 0, "p=0.0 AI round scores 0");
            Require(blank.RackPoints[0] == 0 && blank.DeepPoints[1] == 0, "p=0.0 breakdowns are all zero");

            RequireThrows<ArgumentOutOfRangeException>(() => ThreePointTournamentBracket.SimulateAiRound(0, TournamentStage.SemiFinal, 1.5, 0, new Random(1)), "make probability above 1 is rejected");
            RequireThrows<ArgumentException>(() => ThreePointTournamentBracket.SimulateAiRound(0, TournamentStage.SuddenDeath, 0.5, 0, new Random(1)), "AI rounds are only simulated in semifinal or final");
            RequireThrows<ArgumentOutOfRangeException>(() => ThreePointTournamentBracket.SimulateAiRound(0, TournamentStage.SemiFinal, 0.5, 5, new Random(1)), "money rack 5 is rejected");
            RequireThrows<ArgumentNullException>(() => ThreePointTournamentBracket.SimulateAiRound(0, TournamentStage.SemiFinal, 0.5, 0, null), "null rng is rejected");
        }

        private static void VerifyMoneyRackRolls()
        {
            var bracket = new ThreePointTournamentBracket(3);
            for (int i = 0; i < 100; i++)
            {
                int rack = bracket.RollMoneyRack();
                Require(rack >= 0 && rack < 5, "player money rack stays in 0-4");
                int aiRack = bracket.RollAiMoneyRack();
                Require(aiRack == 0 || aiRack == 2 || aiRack == 4, "AI money rack is one of 0/2/4");
            }
        }

        // ---- Full tournament flows ----

        private static TournamentEntrant[] FourEntrants()
        {
            return new[]
            {
                new TournamentEntrant("curry", true, 88),
                new TournamentEntrant("kobe", false, 82),
                new TournamentEntrant("mj", false, 85),
                new TournamentEntrant("tmac", false, 80)
            };
        }

        private static void VerifyFullTournamentChampion()
        {
            var bracket = new ThreePointTournamentBracket(7);
            int published = 0;
            bracket.NoticePublished += _ => published++;
            Require(bracket.Mode == GameModeKind.ThreePointContest, "bracket mode is ThreePointContest");
            var order = bracket.BeginTournament(FourEntrants());
            Require(bracket.Stage == TournamentStage.SemiFinal, "tournament starts in the semifinal");
            Require(order.Count == 4, "semifinal turn order covers 4 entrants");
            Require(IsPermutation(order, 4), "semifinal turn order is a permutation of the 4 entrants");

            PlayStageRounds(bracket, 30, 22, 6, 1, 0.0);
            Require(bracket.Stage == TournamentStage.SemiFinal, "player advanced, semifinal decided");
            Require(bracket.Standings.Count == 4, "semifinal board has 4 rows");
            Require(bracket.Standings[0].EntrantIndex == bracket.PlayerIndex && bracket.Standings[0].Rank == 1 && bracket.Standings[0].Score == 30 && bracket.Standings[0].Advanced, "player tops the semifinal board at 30");
            Require(bracket.FinalistIndex == 1, "other finalist is the first AI entrant on a 0-0-0 tiebreak");
            Require(bracket.ScoreOf(bracket.PlayerIndex, TournamentStage.SemiFinal) == 30, "player semifinal score is 30");
            Require(bracket.HasRecordedScore(1, TournamentStage.SemiFinal), "AI entrant has a recorded semifinal score");
            Require(!bracket.HasRecordedScore(bracket.PlayerIndex, TournamentStage.Final), "no final score recorded yet");

            var finalOrder = bracket.BeginFinal();
            Require(bracket.Stage == TournamentStage.Final, "final starts after the semifinal");
            Require(finalOrder.Count == 2, "final turn order covers player + finalist");
            PlayStageRounds(bracket, 35, 24, 7, 2, 0.0);
            Require(bracket.Stage == TournamentStage.Complete, "tournament completes after the final");
            Require(bracket.Outcome == TournamentOutcome.Champion, "higher final score takes the title");
            Require(bracket.ScoreOf(bracket.PlayerIndex, TournamentStage.Final) == 35, "player final score is 35");
            Require(!bracket.WonBySuddenDeathMarathon, "no marathon flag on a clean final win");

            VerifyNoticesOrdered(bracket);
            Require(published == bracket.Notices.Count, "every notice is also pushed through NoticePublished");
            bool ended = false;
            foreach (var notice in bracket.Notices)
                if (notice.Kind == TournamentEvent.TournamentEnded) ended = true;
            Require(ended, "tournament end is in the notice log");
        }

        private static void VerifyPlayerEliminated()
        {
            var bracket = new ThreePointTournamentBracket(11);
            bracket.BeginTournament(FourEntrants());
            PlayStageRounds(bracket, 5, 5, 0, 0, 1.0);
            Require(bracket.Stage == TournamentStage.Complete, "elimination ends the tournament in the semifinal");
            Require(bracket.Outcome == TournamentOutcome.Eliminated, "last place in the semifinal is eliminated");
            Require(bracket.Standings[3].EntrantIndex == bracket.PlayerIndex && bracket.Standings[3].Rank == 4, "player is last on the semifinal board");
            RequireThrows<InvalidOperationException>(() => bracket.BeginFinal(), "eliminated player cannot start a final");
        }

        private static void VerifyTiedFinalSuddenDeath()
        {
            var bracket = NewTiedFinalBracket(21);
            int deep = bracket.BeginSuddenDeathRound();
            Require(deep == 0 || deep == 1, "sudden-death deep spot is 0 or 1");
            Require(bracket.SuddenDeathRound == 1, "first sudden-death round started");
            Require(bracket.SuddenDeathDeepIndex == deep, "deep spot is stored on the bracket");
            bracket.ResolveSuddenDeathRound(true, false);
            Require(bracket.Stage == TournamentStage.Complete, "player make + AI miss ends the tournament");
            Require(bracket.Outcome == TournamentOutcome.Champion, "player make + AI miss takes the title");
            Require(!bracket.WonBySuddenDeathMarathon, "no marathon flag on a first-round sudden-death win");
        }

        private static void VerifySuddenDeathMarathon()
        {
            var bracket = NewTiedFinalBracket(22);
            bracket.BeginSuddenDeathRound();
            bracket.ResolveSuddenDeathRound(true, true);
            Require(bracket.Stage == TournamentStage.SuddenDeath, "both make goes to another sudden-death round");
            bracket.BeginSuddenDeathRound();
            Require(bracket.SuddenDeathRound == 2, "second sudden-death round started");
            bracket.ResolveSuddenDeathRound(false, false);
            Require(bracket.Stage == TournamentStage.SuddenDeath, "both miss goes to another sudden-death round");
            bracket.BeginSuddenDeathRound();
            Require(bracket.SuddenDeathRound == 3, "third sudden-death round started");
            bracket.ResolveSuddenDeathRound(true, true);
            Require(bracket.Stage == TournamentStage.Complete, "third tied round ends the tournament");
            Require(bracket.Outcome == TournamentOutcome.Champion, "player wins the 3-round marathon");
            Require(bracket.WonBySuddenDeathMarathon, "marathon flag is set after 3 tied rounds");
        }

        private static void VerifySuddenDeathRunnerUp()
        {
            var bracket = NewTiedFinalBracket(23);
            bracket.BeginSuddenDeathRound();
            bracket.ResolveSuddenDeathRound(false, true);
            Require(bracket.Stage == TournamentStage.Complete, "player miss + AI make ends the tournament");
            Require(bracket.Outcome == TournamentOutcome.RunnerUp, "player miss + AI make is runner-up");
            Require(!bracket.WonBySuddenDeathMarathon, "no marathon flag on a first-round sudden-death loss");
        }

        private static ThreePointTournamentBracket NewTiedFinalBracket(uint seed)
        {
            var bracket = new ThreePointTournamentBracket(seed);
            bracket.BeginTournament(FourEntrants());
            PlayStageRoundsLive(bracket, 30, 22, 6, 1, 0, 0, 0, 0);
            Require(bracket.Stage == TournamentStage.SemiFinal, "player advanced to the final");
            bracket.BeginFinal();
            PlayStageRoundsLive(bracket, 20, 14, 4, 1, 20, 14, 4, 1);
            Require(bracket.Stage == TournamentStage.SuddenDeath, "tied final goes to sudden death");
            Require(bracket.SuddenDeathRound == 0, "no sudden-death round played yet");
            return bracket;
        }

        // ---- Guard rails ----

        private static void VerifyGuardRails()
        {
            var bracket = new ThreePointTournamentBracket(31);
            RequireThrows<ArgumentException>(() => bracket.BeginTournament(new[] { new TournamentEntrant("curry", true, 88) }), "one entrant is not a tournament");
            RequireThrows<ArgumentException>(() => bracket.BeginTournament(new[]
            {
                new TournamentEntrant("a", true, 50), new TournamentEntrant("b", true, 50),
                new TournamentEntrant("c", false, 50), new TournamentEntrant("d", false, 50),
                new TournamentEntrant("e", false, 50)
            }), "five entrants exceed the player + 3 opponents cap");
            RequireThrows<ArgumentException>(() => bracket.BeginTournament(new[]
            {
                new TournamentEntrant("a", true, 50), new TournamentEntrant("b", true, 50)
            }), "two players are rejected");
            RequireThrows<ArgumentException>(() => bracket.BeginTournament(new[]
            {
                new TournamentEntrant("a", false, 50), new TournamentEntrant("b", false, 50)
            }), "no player is rejected");
            RequireThrows<ArgumentException>(() => new TournamentEntrant("", true, 50), "empty entrant name is rejected");
            RequireThrows<ArgumentOutOfRangeException>(() => new TournamentEntrant("x", true, 101), "skill rating above 100 is rejected");
            RequireThrows<ArgumentOutOfRangeException>(() => new TournamentRoundResult(0, TournamentStage.SemiFinal, 41, 27, 9, 2, null, null), "round score above 40 is rejected");

            bracket.BeginTournament(FourEntrants());
            RequireThrows<InvalidOperationException>(() => bracket.BeginSuddenDeathRound(), "sudden death cannot start outside a tied final");
            RequireThrows<InvalidOperationException>(() => bracket.ResolveSuddenDeathRound(true, false), "sudden death cannot resolve outside a tied final");
            Require(!bracket.SimulateSuddenDeathAiMake(0.0), "AI sudden-death make with p=0 is always false");
            RequireThrows<ArgumentOutOfRangeException>(() => bracket.SimulateSuddenDeathAiMake(1.5), "sudden-death probability above 1 is rejected");

            var config = bracket.BeginEntrantRound();
            Require(config.Sequence.Length == 27 && config.RoundSeconds == 70, "live round hands the shooter 27 balls and 70 seconds");
            RequireThrows<InvalidOperationException>(() => bracket.BeginEntrantRound(), "a second live round cannot start while one is in progress");
            int other = bracket.CurrentEntrantIndex == 0 ? 1 : 0;
            RequireThrows<InvalidOperationException>(() => bracket.RecordRoundResult(
                new TournamentRoundResult(other, TournamentStage.SemiFinal, 10, 10, 0, 0, null, null)), "a result for another entrant is rejected");
            RequireThrows<InvalidOperationException>(() => bracket.BeginFinal(), "final cannot start before the semifinal is decided");
        }

        // ---- Shared round drivers ----

        /// <summary>Player rounds live, AI rounds simulated (Web simAI).</summary>
        private static void PlayStageRounds(ThreePointTournamentBracket bracket, int playerScore, int playerMakes, int playerMoneyMakes, int playerDeepMakes, double aiProbability)
        {
            while ((bracket.Stage == TournamentStage.SemiFinal || bracket.Stage == TournamentStage.Final) && bracket.CurrentEntrantIndex >= 0)
            {
                int entrant = bracket.CurrentEntrantIndex;
                if (entrant == bracket.PlayerIndex)
                {
                    var config = bracket.BeginEntrantRound();
                    Require(config.Sequence.Length == ThreePointTournamentBracket.TotalBalls, "live round hands the shooter 27 balls");
                    Require(config.RoundSeconds == ThreePointTournamentBracket.RoundSeconds, "live round clock is 70s");
                    bracket.RecordRoundResult(new TournamentRoundResult(entrant, bracket.Stage, playerScore, playerMakes, playerMoneyMakes, playerDeepMakes, null, null));
                }
                else
                {
                    bracket.SimulateAiEntrantRound(aiProbability);
                }
            }
        }

        /// <summary>Every round recorded live (used when both sides need exact scores).</summary>
        private static void PlayStageRoundsLive(ThreePointTournamentBracket bracket, int playerScore, int playerMakes, int playerMoneyMakes, int playerDeepMakes, int aiScore, int aiMakes, int aiMoneyMakes, int aiDeepMakes)
        {
            while ((bracket.Stage == TournamentStage.SemiFinal || bracket.Stage == TournamentStage.Final) && bracket.CurrentEntrantIndex >= 0)
            {
                int entrant = bracket.CurrentEntrantIndex;
                bool isPlayer = entrant == bracket.PlayerIndex;
                bracket.BeginEntrantRound();
                bracket.RecordRoundResult(isPlayer
                    ? new TournamentRoundResult(entrant, bracket.Stage, playerScore, playerMakes, playerMoneyMakes, playerDeepMakes, null, null)
                    : new TournamentRoundResult(entrant, bracket.Stage, aiScore, aiMakes, aiMoneyMakes, aiDeepMakes, null, null));
            }
        }

        private static bool IsPermutation(IReadOnlyList<int> order, int count)
        {
            if (order.Count != count) return false;
            var seen = new bool[count];
            foreach (int index in order)
            {
                if (index < 0 || index >= count || seen[index]) return false;
                seen[index] = true;
            }
            return true;
        }

        private static void VerifyNoticesOrdered(ThreePointTournamentBracket bracket)
        {
            long previous = 0;
            foreach (var notice in bracket.Notices)
            {
                Require(notice.Sequence == previous + 1, "notices are append-only with sequence " + (previous + 1));
                previous = notice.Sequence;
            }
            Require(previous > 0, "at least one notice was published");
        }

        // ---- Localization catalog (AiBALocalization, 55 keys) ----

        private static void VerifyLocalizationKeys()
        {
            string[] keys =
            {
                "mode.classic", "mode.speed100", "mode.contest", "mode.practice", "mode.battle", "mode.lastshot", "mode.panoramic",
                "hud.score", "hud.streak", "hud.accuracy", "hud.retry", "hud.menu", "hud.next_spot", "hud.super_10pt", "hud.hold_shoot",
                "hero.heating_up", "hero.on_fire", "hero.unstoppable", "hero.buzzer_beater", "hero.super_10", "hero.money_ball", "hero.perfect_rack",
                "venue.indoor", "venue.theater90s", "venue.outdoorSunny", "venue.rainyCourt", "venue.flowerCourt", "venue.walkingCastle", "venue.rainforest",
                "venue.medCliff", "venue.shonanCoast", "venue.beachSunset", "venue.christmasEve", "venue.arcticSnow", "venue.spanishQuarter", "venue.lunarCrater", "venue.tokyoRooftop",
                "contest.semifinal", "contest.final", "contest.board", "contest.advance_top2", "contest.advance", "contest.to_final",
                "contest.order_semi", "contest.order_final", "contest.order_redraw", "contest.sudden_death", "contest.sudden_death_shot", "contest.tied",
                "contest.champion", "contest.runner_up", "contest.rules", "contest.round_70s", "contest.semi_over", "contest.final_over"
            };
            Require(keys.Length == 55, "localization catalog covers 55 keys (7 mode + 8 hud + 7 hero + 15 venue + 18 contest)");
            var seen = new HashSet<string>();
            foreach (string key in keys)
                Require(seen.Add(key), "key " + key + " appears once in the expected list");

            AiBALanguage original = AiBALocalization.Current;
            try
            {
                AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
                foreach (string key in keys)
                {
                    string zh = AiBALocalization.T(key);
                    Require(!string.IsNullOrEmpty(zh) && zh != key, "zh text present for " + key);
                }
                Require(AiBALocalization.T("venue.indoor") == "室内经典", "venue.indoor zh is 室内经典");
                Require(AiBALocalization.T("contest.champion") == "aiBA 冠军诞生！", "contest.champion zh is aiBA 冠军诞生！");

                AiBALocalization.SetLanguage(AiBALanguage.EnUS);
                foreach (string key in keys)
                {
                    string en = AiBALocalization.T(key);
                    Require(!string.IsNullOrEmpty(en) && en != key, "en text present for " + key);
                }
                Require(AiBALocalization.T("venue.indoor") == "Classic indoor", "venue.indoor en is Classic indoor");
                Require(AiBALocalization.T("contest.champion") == "CYBER COURT CHAMPION", "contest.champion en is CYBER COURT CHAMPION");

                Require(AiBALocalization.T("no.such.key") == "no.such.key", "unknown key falls back to the key itself");
                AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
                AiBALocalization.ToggleLanguage();
                Require(AiBALocalization.Current == AiBALanguage.EnUS, "toggle flips zh to en");
                AiBALocalization.ToggleLanguage();
                Require(AiBALocalization.Current == AiBALanguage.ZhCN, "toggle flips en back to zh");
            }
            finally
            {
                AiBALocalization.SetLanguage(original);
            }
        }

        // ---- Helpers ----

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][TT-04] " + name);
        }

        private static void RequireThrows<T>(Action action, string name) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("[AiBA][TT-04] " + name + " threw " + ex.GetType().Name + " instead of " + typeof(T).Name);
            }
            throw new InvalidOperationException("[AiBA][TT-04] " + name + " did not throw");
        }
    }
}
