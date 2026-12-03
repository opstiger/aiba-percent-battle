using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class RackRushLiveCoreWiringCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity", OpenSceneMode.Single);
            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            var commands = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>();
            Require(presenter != null && commands != null && presenter.FlightBallTransform != null, "TrainingGym scene bindings");

            var origin = new CourtPoint { y = 2.6, z = -.96 };
            var settings = new RackRushShotSettings(origin, .78 + 7.04 * .062, 74, 120, 8);
            var session = new RackRushSession(settings, ShotDifficulty.Normal, 2024);
            session.SnapshotPublished += snapshot =>
            {
                Require(presenter.TryApplySnapshot(snapshot), "presenter rejected fresh snapshot");
                commands.SyncClockTick(snapshot.tick, session.AcceptsInput, snapshot.paused);
            };
            session.NoticePublished += notice =>
                Require(presenter.TryApplyNotice(notice), "presenter rejected fresh notice");
            commands.CommandEmitted += command =>
            {
                if (command.kind == RackRushInput.Start || command.kind == RackRushInput.Retry)
                    Require(presenter.BeginRun(command.runId), "presenter rejected fresh run");
                Require(session.TryApply(command), $"core rejected {command.kind} at tick {command.tick}");
            };

            void Advance(int ticks) => session.Advance(ticks / 60.0);

            commands.RequestStart(1);
            Require(presenter.ActiveRunId == 1 && presenter.Level == 1 && presenter.TotalScore == 0 &&
                session.CanShoot && session.RackStock == 4 && session.LevelTarget == 20, "first playable run");
            commands.RequestBeginCharge();
            for (var frame = 0; frame < 73; frame++) session.Advance(1.0 / 120);
            Require(session.Current.tick == 36 && Math.Abs(session.Charge01 - .72) < 1e-9,
                "fractional render frames must advance whole simulation ticks only");
            session.Advance(1.0 / 120);
            Require(session.Current.tick == 37 && Math.Abs(session.Charge01 - .74) < 1e-9,
                "accumulated frames must produce the same release time as 60 Hz");
            commands.RequestRelease();
            Advance(6);
            Require(presenter.BallReleasedTriggerCount == 1 && presenter.CurrentSnapshot.ballPosition.Equals(origin) &&
                presenter.Phase == RackRushPhase.Flight && presenter.FlightBallTransform.gameObject.activeSelf,
                "same-tick launch uses the core release point and activates the scene ball");

            Advance(20);
            commands.RequestPause();
            Advance(1);
            var frozen = presenter.CurrentSnapshot;
            Advance(30);
            Require(frozen.paused && presenter.CurrentSnapshot.ballPosition.Equals(frozen.ballPosition) &&
                presenter.CurrentSnapshot.remainingTicks == frozen.remainingTicks, "pause freezes the presented ball and timer");
            commands.RequestResume();
            Advance(25);
            Require(session.CanShoot && session.HasHeldBall && session.BallInFlight && session.RackStock == 3,
                "held ball and launch readiness must remain available during the previous ball flight");
            Advance(225);
            Require(presenter.ShotResolvedTriggerCount == 1 && presenter.LastShotMade && presenter.TotalScore == 2 &&
                session.LevelScore == 2 && session.Makes == 1,
                "ideal release must make one basket and report two points to the scene");

            commands.RequestBeginCharge();
            Advance(1);
            commands.RequestRelease();
            Advance(250);
            Require(presenter.BallReleasedTriggerCount == 2 && presenter.ShotResolvedTriggerCount == 2 &&
                !presenter.LastShotMade && presenter.TotalScore == 2, "early release must miss with no extra score");
            Advance(1800);
            Require(presenter.Phase == RackRushPhase.Finished, "run must display the core's timeout settlement");

            commands.RequestRetry(2);
            Require(presenter.ActiveRunId == 2 && presenter.CurrentSnapshot.tick == 0 && presenter.TotalScore == 0 &&
                presenter.ShotResolvedTriggerCount == 0, "retry must clear the presented run");
            Require(!presenter.TryApplyNotice(new RackRushNotice
            {
                runId = 1, sequence = long.MaxValue, tick = 1, kind = RackRushEvent.ShotResolved, made = true, points = 2
            }), "old run notice must not reach the restarted scene");
            commands.RequestBeginCharge();
            session.Advance(1.0 / 120);
            session.Leave();
            Advance(120);
            Require(!session.AcceptsInput && !session.CanShoot && !session.HasHeldBall && session.Charge01 == 0 &&
                session.Current.tick == 0, "leaving must stop simulation and hide the held ball");
            Require(!session.TryApply(new RackRushCommand
            {
                runId = 2, sequence = long.MaxValue, tick = 0, kind = RackRushInput.Release
            }), "late release must be ignored after leaving");
            commands.RequestStart(3);
            session.Advance(1.0 / 120);
            Require(session.Current.runId == 3 && session.Current.tick == 0 && session.Makes == 0 &&
                session.LevelResults.Count == 0, "reopening must clear the previous match and partial clock step");
            Debug.Log("[AiBA][INT-01] PASS production clock, scene adapter, C# make/miss, supply overlap, pause, retry and exit");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][INT-01] " + message);
        }
    }
}
