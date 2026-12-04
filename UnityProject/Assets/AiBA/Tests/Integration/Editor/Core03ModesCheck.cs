using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    /// <summary>
    /// CORE-03 automated deterministic verification for Speed 100, Classic 3PT Contest (70s 5-spot),
    /// and Free Practice modes.
    /// Entry: -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run
    /// </summary>
    public static class Core03ModesCheck
    {
        public static void Run()
        {
            var origin = new CourtPoint { y = 2.52, z = -0.37 };
            var seconds = (0.78 + (origin.z - (-7.25)) * 0.062) * 1.10;
            var shot = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);

            VerifySpeed100(shot);
            VerifyThreePointContest(shot);
            VerifyFreePractice(shot);

            Debug.Log("[AiBA][CORE-03] PASS Speed 100 (3/4pt race to 100), 3PT Contest (70s 5-spot 25-ball 1/2pt + money rack), and Free Practice (no timer + 5-spot cycle)");
        }

        private static void VerifySpeed100(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.RackRushSpeed100);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Speed100 start");
            Require(session.LevelTarget == 100, $"Speed100 target expected 100, got {session.LevelTarget}");

            long seq = 2;
            int firstMakePts = 0;
            session.NoticePublished += n =>
            {
                if (n.kind == RackRushEvent.ShotResolved && n.made && firstMakePts == 0)
                    firstMakePts = n.points;
            };

            // Shoot ideal-power shots until 100 PTS reached
            for (int guard = 0; guard < 12000 && !session.Current.phase.Equals(RackRushPhase.Finished); guard++)
            {
                if (session.CanShoot)
                {
                    Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Speed100 charge");
                    while (session.Charge01 < 0.74 && session.AcceptsInput)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(firstMakePts == 3, $"Speed100 normal shot expected 3 pts, got {firstMakePts}");
            Require(session.Current.phase == RackRushPhase.Finished && session.Completed && session.Current.totalScore >= 100,
                $"Speed100 should finish >=100 pts, got phase={session.Current.phase} score={session.Current.totalScore}");

            // Retry clears everything cleanly
            Require(session.TryApply(new RackRushCommand { runId = 2, sequence = 1, tick = 0, kind = RackRushInput.Retry }), "Speed100 retry");
            Require(session.Current.totalScore == 0 && session.Attempts == 0 && session.ElapsedTicks == 0, "Speed100 retry cleared state");
        }

        private static void VerifyThreePointContest(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.ThreePointContest);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Contest start");
            Require(session.Current.remainingTicks == 70 * 60, $"Contest expected 70s clock, got {session.Current.remainingTicks}");
            Require(session.ActiveSpotIndex == 0, $"Contest expected start at Spot 0, got {session.ActiveSpotIndex}");

            long seq = 2;
            int maxSpotSeen = 0;
            bool sawOnePt = false;
            bool sawTwoPt = false;
            session.NoticePublished += n =>
            {
                if (n.kind == RackRushEvent.ShotResolved && n.made)
                {
                    if (n.points == 1) sawOnePt = true;
                    if (n.points == 2) sawTwoPt = true;
                }
            };

            for (int guard = 0; guard < 5000 && session.Current.phase != RackRushPhase.Finished; guard++)
            {
                if (session.ActiveSpotIndex > maxSpotSeen) maxSpotSeen = session.ActiveSpotIndex;
                if (session.CanShoot)
                {
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge });
                    while (session.Charge01 < 0.74 && session.AcceptsInput && session.Current.phase == RackRushPhase.Charging)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(session.Current.phase == RackRushPhase.Finished, "Contest must finish after 25 balls or 70s");
            Require(session.Attempts == 25, $"Contest expected 25 attempts, got {session.Attempts}");
            Require(maxSpotSeen == 4, $"Contest expected to visit all 5 spots (0..4), maxSeen={maxSpotSeen}");
            Require(sawOnePt && sawTwoPt, $"Contest expected both 1-pt and 2-pt moneyball makes (1pt={sawOnePt}, 2pt={sawTwoPt})");
            Require(session.Current.totalScore > 0 && session.Current.totalScore <= 34, $"Contest score out of 1..34 range: {session.Current.totalScore}");

            Require(session.TryApply(new RackRushCommand { runId = 2, sequence = 1, tick = 0, kind = RackRushInput.Retry }), "Contest retry");
            Require(session.ActiveSpotIndex == 0 && session.Current.totalScore == 0 && session.Attempts == 0, "Contest retry reset to Spot 0");
        }

        private static void VerifyFreePractice(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.FreePractice);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Practice start");

            // Advance 120 seconds -> must never time out
            session.Advance(120.0);
            Require(session.Current.phase != RackRushPhase.Finished && session.AcceptsInput, "Practice must never time out");

            // Cycle all 5 spots cleanly
            for (int s = 0; s < 5; s++)
            {
                session.SetPracticeSpot(s);
                Require(session.ActiveSpotIndex == s && !string.IsNullOrEmpty(session.ActiveSpotLabel), $"Practice spot {s}");
            }

            // Take a shot and verify make + streak tracking
            long seq = 2;
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Practice charge");
            while (session.Charge01 < 0.74) session.Advance(1.0 / 60.0);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release }), "Practice release");
            session.Advance(3.0);
            Require(session.Attempts == 1 && session.Makes == 1 && session.BestStreak == 1,
                $"Practice expected 1/1 make & streak 1, got {session.Makes}/{session.Attempts} streak={session.BestStreak}");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][CORE-03] " + message);
        }
    }
}
