using System;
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
            var rules = new ClassicRackRush(settings, ShotDifficulty.Normal, 2024);

            void Publish()
            {
                var snapshot = rules.Snapshot();
                Require(presenter.TryApplySnapshot(snapshot), "presenter rejected fresh snapshot");
                foreach (var notice in rules.Notices)
                    Require(presenter.TryApplyNotice(notice), "presenter rejected fresh notice");
                rules.ClearNotices();
                commands.SyncClockTick(rules.Tick, snapshot.phase != RackRushPhase.Finished, snapshot.paused);
            }

            void Advance(int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    if (rules.Snapshot().phase == RackRushPhase.Finished) break;
                    rules.Advance();
                    Publish();
                }
            }

            commands.CommandEmitted += command =>
            {
                Require(rules.TryApply(command), $"core rejected {command.kind} at tick {command.tick}");
                if (command.kind != RackRushInput.Start && command.kind != RackRushInput.Retry) return;
                Require(presenter.BeginRun(command.runId), "presenter rejected fresh run");
                Publish();
            };

            commands.RequestStart(1);
            Require(presenter.ActiveRunId == 1 && presenter.Level == 1 && presenter.TotalScore == 0, "first playable run");
            commands.RequestBeginCharge();
            Advance(37);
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
            Advance(250);
            Require(presenter.ShotResolvedTriggerCount == 1 && presenter.LastShotMade && presenter.TotalScore == 2,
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
            Debug.Log("[AiBA][INT-01] PASS real command adapter, C# make/miss, pause, timeout, presenter and retry");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][INT-01] " + message);
        }
    }
}
