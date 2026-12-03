using System;
using System.IO;
using System.Linq;
using AiBA.Contracts;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class ClassicRackRushCheck
    {
        private const uint Seed = 2024;
        private const int ChargeTicks = 37;

        public static void Run()
        {
            VerifyFrozenRandom();
            VerifyFrozenWebMatch();
            VerifyRoundAndRetry();
            VerifyPauseFreezesSupply();
            VerifyBuzzer();
            VerifyFinalRush();
            Debug.Log("[AiBA][CORE-02] PASS Classic Rack Rush: RNG, scoring, supply, pause, retry, buzzer and six rounds");
        }

        private static void VerifyFrozenRandom()
        {
            // Captured from src/core/rng.js at 71d3509 with seed 2024.
            uint[] expected =
            {
                3486492848, 3052955074, 2793987405, 2943453892, 2228833736,
                2858743618, 1547667217, 681987076, 1976513794, 3015992856
            };
            var random = new ShotRandom(Seed);
            foreach (var value in expected) Require(random.Roll() == value / 4294967296.0, "frozen RNG draw differs");
        }

        [Serializable]
        private sealed class WebMatch
        {
            public WebSource source = new();
            public WebObservation[] observations = Array.Empty<WebObservation>();
        }

        [Serializable]
        private sealed class WebSource
        {
            public string baselineWebSha = "";
            public uint seed;
            public string player = "";
            public string difficulty = "";
            public string scene = "";
        }

        [Serializable]
        private sealed class WebObservation
        {
            public string kind = "";
            public int number;
            public int afterShot;
            public double remainingSeconds;
            public double power;
            public double[] simulationOrigin = Array.Empty<double>();
            public int value;
            public bool made;
            public int total;
        }

        private static void VerifyFrozenWebMatch()
        {
            var path = Path.Combine(Application.dataPath, "..", "TestData", "rack-rush-web-reference-v2.49.16.json");
            var reference = JsonUtility.FromJson<WebMatch>(File.ReadAllText(path));
            var metadata = reference.source;
            Require(metadata.baselineWebSha == "71d350909d13859c5ad2626d4e6cedce5ad33c3c" &&
                metadata.player == "curry" && metadata.scene == "indoor" && metadata.difficulty == "normal",
                "expected the frozen indoor Curry match");
            var releases = reference.observations.Where(row => row.kind == "release").ToArray();
            var results = reference.observations.Where(row => row.kind == "resolved").ToArray();
            Require(releases.Length == 10 && results.Length == releases.Length, "ten captured releases and resolutions");
            var first = releases[0];
            Require(first.simulationOrigin.Length == 3, "frozen canonical release position for Curry");
            var origin = new CourtPoint
            {
                x = first.simulationOrigin[0], y = first.simulationOrigin[1], z = first.simulationOrigin[2]
            };
            var zToRim = origin.z + 8;
            var distance = Math.Sqrt(origin.x * origin.x + zToRim * zToRim);
            // Frozen Curry profile scales flight time and the normal sweet zone by 1.10.
            // The web fixture sets power directly. Choose a test charge rate that hits that same power.
            var chargeRate = first.power * ClassicRackRush.TicksPerSecond / ChargeTicks;
            var settings = new RackRushShotSettings(origin, 1.10 * (.78 + distance * .062), first.power, chargeRate, 5.5 * 1.10);
            var match = new Match(settings, ShotDifficulty.Normal, metadata.seed);
            var expectedScore = 0;

            for (var i = 0; i < releases.Length; i++)
            {
                var release = releases[i];
                var result = results[i];
                Require(release.number == i + 1 && result.afterShot == release.number &&
                    release.power == first.power && release.simulationOrigin.SequenceEqual(first.simulationOrigin),
                    $"web shot {i + 1}: expected complete capture with fixed aim and power");
                var inputTick = (int)Math.Round((30 - release.remainingSeconds) * ClassicRackRush.TicksPerSecond);
                var advanceTicks = inputTick - ChargeTicks - match.Rules.Tick;
                Require(advanceTicks >= 0, $"web shot {i + 1}: captured schedule is out of order");
                match.Advance(advanceTicks);
                Require(match.Rules.CanShoot, $"web shot {i + 1}: missing supplied ball at captured charge start");
                match.Shoot(ChargeTicks);
                Require(match.Rules.Tick == inputTick, $"web shot {i + 1}: release command tick");
                match.Until(() => match.Rules.Notices.Any(n => n.shotId == release.number &&
                    n.kind == RackRushEvent.BallReleased), 12, "release animation");
                var launched = match.Rules.Notices.Single(n => n.shotId == release.number &&
                    n.kind == RackRushEvent.BallReleased);
                Require(launched.ballPosition.Equals(origin), $"web shot {i + 1}: canonical release point");
            }

            match.Until(() => match.Rules.Notices.Count(n => n.kind == RackRushEvent.ShotResolved) == releases.Length,
                300, "all frozen shots resolved");
            for (var i = 0; i < results.Length; i++)
            {
                var number = i + 1;
                var result = results[i];
                var actual = match.Rules.Notices.Single(n => n.shotId == number && n.kind == RackRushEvent.ShotResolved);
                expectedScore += actual.points;
                Require(actual.made == result.made && actual.points == (result.made ? releases[i].value : 0) &&
                    expectedScore == result.total, $"web shot {number}: expected {result.made}/{result.total}, got {actual.made}/{expectedScore}");
            }
            Debug.Log($"[AiBA][CORE-01] PASS frozen Curry replay: matched release origin, hit/miss and scoring for {results.Length} shots");
        }

        private static void VerifyRoundAndRetry()
        {
            var match = new Match();
            Require(match.Rules.CanShoot && match.Rules.RemainingTicks == 1800 && match.Rules.RackStock == 4,
                "Classic normal must start with one ball in hand and four on the rack");
            match.Send(RackRushInput.BeginCharge);
            match.Rules.Advance();
            match.Send(RackRushInput.CancelCharge);
            Require(match.Rules.CanShoot && match.Rules.Attempts == 0, "cancel must retain the held ball");

            for (var shot = 0; shot < 10; shot++)
            {
                match.Until(() => match.Rules.CanShoot, 180, "next ball");
                var money = (shot + 1) % 5 == 0;
                Require(match.Rules.IsMoneyBallInHand == money, $"shot {shot + 1}: held ball color");
                match.Shoot(ChargeTicks);
                Require(match.Rules.ReleasePending && match.Rules.IsMoneyBallInHand == money,
                    $"shot {shot + 1}: keep the committed ball type until release");
                if (shot != 0) continue;

                match.Until(() => match.Rules.Snapshot().phase == RackRushPhase.Flight, 10, "first ball in flight");
                match.Rules.Advance();
                match.Send(RackRushInput.Pause);
                var paused = match.Rules.Snapshot();
                var noticeCount = match.Rules.Notices.Count;
                var stock = match.Rules.RackStock;
                match.Advance(100);
                var later = match.Rules.Snapshot();
                Require(later.tick == paused.tick + 100 && later.paused && later.remainingTicks == paused.remainingTicks,
                    "pause must keep input clock advancing while freezing the match clock");
                Require(later.ballPosition.Equals(paused.ballPosition) && match.Rules.Score == paused.totalScore &&
                    match.Rules.RackStock == stock && match.Rules.Notices.Count == noticeCount,
                    "pause must freeze ball position, score, supply and simulation events");
                match.Send(RackRushInput.Resume);
            }

            match.Until(() => match.Rules.Notices.Count(n => n.kind == RackRushEvent.ShotResolved) == 10, 300, "10 resolutions");
            var shots = match.Rules.Notices.Where(n => n.kind == RackRushEvent.ShotResolved).ToArray();
            Require(shots.Select(n => n.points).SequenceEqual(new[] { 2, 2, 2, 2, 3, 2, 2, 2, 2, 3 }),
                $"frozen round-one score pattern differs: {string.Join(",", shots.Select(n => n.points))}");
            Require(match.Rules.Score == 22 && match.Rules.Attempts == 10, "normal first round should match 10 shots, 22 points");
            Require(match.Rules.Notices.Count(n => n.kind == RackRushEvent.BallReady) == 11, "supply must keep feeding after initial stock");
            match.Until(() => match.Rules.Snapshot().level == 2, 2200, "advance to round two");
            var passed = match.Rules.LevelResults[0];
            Require(passed.Passed && passed.Target == 20 && passed.Attempts == 10 && passed.Makes == 10, "round-one record");
            Require(match.Rules.RemainingTicks == 2100 && match.Rules.RackStock == 4, "next round clock and stock");
            match.Until(() => match.Rules.Snapshot().phase == RackRushPhase.Finished, 2101, "round-two timeout");
            var failed = match.Rules.LevelResults[1];
            Require(!match.Rules.Completed && !failed.Passed && failed.Target == 30 && failed.Score == 0 && failed.Attempts == 0,
                "zero-shot timeout must record the failed round and end the run");

            match.Retry();
            var reset = match.Rules.Snapshot();
            Require(reset.runId == 2 && reset.tick == 0 && reset.level == 1 && reset.remainingTicks == 1800 &&
                match.Rules.Score == 0 && match.Rules.Attempts == 0 && match.Rules.LevelResults.Count == 0 &&
                match.Rules.Notices.Single().kind == RackRushEvent.BallReady && reset.lastEventSequence == 1 &&
                match.Rules.CanShoot && !reset.paused && match.Rules.RackStock == 4, "retry must discard old session state");
            Require(!match.Rules.TryApply(new RackRushCommand { runId = 1, sequence = 1000, tick = 0, kind = RackRushInput.BeginCharge }),
                "retry must reject delayed inputs from the preceding run");
            match.Shoot(ChargeTicks);
            match.Until(() => match.Rules.Score != 0, 300, "retry first basket");
            var replay = match.Rules.Notices.Single(n => n.kind == RackRushEvent.ShotResolved);
            Require(replay.points == shots[0].points && replay.ballPosition.Equals(shots[0].ballPosition), "retry must reset seeded flight");

            Require(match.Rules.TryApply(new RackRushCommand { runId = 3, sequence = 1, tick = 0, kind = RackRushInput.Start }),
                "starting again from the menu must accept a fresh run ID");
            Require(match.Rules.Tick == 0 && match.Rules.Score == 0 && match.Rules.Attempts == 0 &&
                match.Rules.Notices.Single().runId == 3, "starting again must clear the preceding run and flight");
        }

        private static void VerifyPauseFreezesSupply()
        {
            var match = new Match();
            match.Shoot(ChargeTicks);
            match.Until(() => match.Rules.CanShoot, 120, "second ball");
            Require(match.Rules.RackStock == 3, "second ball must leave three on the rack");
            Require(match.Rules.TryGetRefill(out var start) && start.SlotIndex == 3 && start.Progress == 0,
                "refill animation starts at the next empty slot");
            match.Advance(73);
            var hasRefillBeforePause = match.Rules.TryGetRefill(out var beforePause);
            Require(match.Rules.RackStock == 3 && hasRefillBeforePause &&
                beforePause.Progress > 0.98f && beforePause.Progress < 1f,
                "assistant should be one tick from filling the next slot");
            match.Send(RackRushInput.Pause);
            match.Advance(120);
            Require(match.Rules.RackStock == 3 && match.Rules.TryGetRefill(out var afterPause) &&
                afterPause.Progress == beforePause.Progress && afterPause.SlotIndex == beforePause.SlotIndex,
                "assistant animation must freeze with the rack while paused");
            match.Send(RackRushInput.Resume);
            match.Rules.Advance();
            Require(match.Rules.RackStock == 4 && !match.Rules.TryGetRefill(out _),
                "refill animation must end on the same tick as the stock change");
            match.Retry();
            Require(!match.Rules.TryGetRefill(out _), "retry clears refill animation state");
        }

        private static void VerifyBuzzer()
        {
            var match = new Match();
            match.Advance(1800 - ChargeTicks);
            match.Send(RackRushInput.BeginCharge);
            match.Advance(ChargeTicks);
            Require(match.Rules.RemainingTicks == 0 && match.Rules.Attempts == 0 && match.Rules.LevelResults.Count == 0,
                "buzzer must wait for the queued release");
            match.Send(RackRushInput.Pause);
            match.Advance(60);
            Require(match.Rules.Attempts == 0 && match.Rules.LevelResults.Count == 0, "pause must hold the queued release");
            match.Send(RackRushInput.Resume);
            match.Until(() => match.Rules.Snapshot().phase == RackRushPhase.Finished, 300, "buzzer settlement");
            var order = match.Rules.Notices.Select(n => n.kind).ToArray();
            Require(order.SequenceEqual(new[] { RackRushEvent.BallReady, RackRushEvent.BallReleased, RackRushEvent.ShotResolved,
                RackRushEvent.LevelEnded, RackRushEvent.RunEnded }), "buzzer must settle only after the last ball");
            var result = match.Rules.LevelResults.Single();
            Require(result.Attempts == 1 && result.Makes == 1 && result.Score == 3 && !result.Passed,
                "buzzer basket must earn the last-ten-second bonus and be recorded once");
        }

        private static void VerifyFinalRush()
        {
            var match = new Match(ShotDifficulty.Easy, 240, idealPower: 72);
            int[] durations = { 30, 35, 40, 40, 45, 30 };
            int[] targets = { 18, 26, 36, 48, 62, 0 };
            for (var level = 0; level < durations.Length; level++)
            {
                Require(match.Rules.Snapshot().level == level + 1 && match.Rules.RemainingTicks == durations[level] * 60,
                    $"round {level + 1} must start with the documented duration");
                var priorAttempts = match.Rules.Attempts;
                while (match.Rules.RemainingTicks > 18)
                {
                    var showMeter = level < 2 ||
                        (level == 2 && match.Rules.RemainingTicks > 1800) ||
                        (level == 3 && match.Rules.Attempts - priorAttempts < 5);
                    Require(match.Rules.PowerMeterVisible == showMeter, $"round {level + 1}: web power meter visibility");
                    if (match.Rules.CanShoot) match.Shoot(18);
                    else match.Rules.Advance();
                }
                match.Until(() => match.Rules.LevelResults.Count == level + 1, 300, $"round {level + 1} result");
                var result = match.Rules.LevelResults[level];
                Require(result.Passed && result.Target == targets[level] && result.Attempts > 0,
                    $"round {level + 1}: expected pass at target {targets[level]}, got {result.Score}");
                if (level < durations.Length - 1)
                    match.Until(() => match.Rules.Snapshot().level == level + 2, 260, "next Classic round");
            }
            Require(match.Rules.Completed && match.Rules.Snapshot().phase == RackRushPhase.Finished &&
                match.Rules.Notices.Count(n => n.kind == RackRushEvent.RunEnded) == 1 &&
                match.Rules.LevelResults.Sum(level => level.Score) == match.Rules.Score, "Final Rush must complete the run once");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][CORE-02] " + message);
        }

        private sealed class Match
        {
            public readonly ClassicRackRush Rules;
            private long runId = 1;
            private long sequence;

            public Match(ShotDifficulty difficulty = ShotDifficulty.Normal, double chargeRate = 120, double idealPower = 74)
                : this(new RackRushShotSettings(new CourtPoint { y = 2.6, z = -.96 }, .78 + 7.04 * .062,
                    idealPower, chargeRate, 8), difficulty, Seed)
            {
            }

            public Match(RackRushShotSettings settings, ShotDifficulty difficulty, uint seed)
            {
                Rules = new ClassicRackRush(settings, difficulty, seed);
                Send(RackRushInput.Start);
            }

            public void Send(RackRushInput kind)
            {
                var opensRun = kind == RackRushInput.Start || kind == RackRushInput.Retry;
                Require(Rules.TryApply(new RackRushCommand { runId = runId, sequence = ++sequence,
                    tick = opensRun ? 0 : Rules.Tick, kind = kind }), $"command {kind} refused at {Rules.Tick}");
            }

            public void Retry()
            {
                runId++;
                sequence = 0;
                Send(RackRushInput.Retry);
            }

            public void Shoot(int ticks)
            {
                Send(RackRushInput.BeginCharge);
                Advance(ticks);
                Send(RackRushInput.Release);
            }

            public void Advance(int ticks)
            {
                for (var i = 0; i < ticks; i++) Rules.Advance();
            }

            public void Until(Func<bool> condition, int limit, string description)
            {
                for (var i = 0; i < limit && !condition(); i++) Rules.Advance();
                Require(condition(), "timed out: " + description);
            }
        }
    }
}
