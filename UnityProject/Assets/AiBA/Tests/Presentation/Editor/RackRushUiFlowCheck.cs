using System;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// UNI-03 automated interactive command & UI flow verification.
    /// Entry: -executeMethod AiBA.Tests.Presentation.RackRushUiFlowCheck.Run
    /// Covers: Start, BeginCharge, CancelCharge, Release, Flight -> ShotResolved -> WaitingForBall -> BallReady,
    /// Pause (timer frozen) / Resume, background recovery, QuitToMenu, Retry (zero state residue), and RunEnded result page.
    /// </summary>
    public static class RackRushUiFlowCheck
    {
        private const string GymScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(GymScenePath, OpenSceneMode.Single);

            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            var replayer = UnityEngine.Object.FindFirstObjectByType<RackRushSampleReplayer>();
            var adapter = UnityEngine.Object.FindFirstObjectByType<RackRushCommandAdapter>();
            var driver = UnityEngine.Object.FindFirstObjectByType<RackRushSampleSessionDriver>();

            Require(presenter != null && replayer != null && adapter != null && driver != null,
                "Missing UNI-03 runtime components in TrainingGym.unity");

            driver.BindComponents(presenter, replayer, adapter);

            // 1. Start interactive run (runId = 1)
            driver.StartInteractiveRun();
            Require(driver.InteractiveModeActive && !driver.IsInMenu && !driver.IsPaused && !driver.IsResultVisible, "started active run");
            Require(presenter.ActiveRunId == 1 && presenter.TotalScore == 0 && driver.BallsRemainingInRack == 5, "clean initial run state");

            // 2. BeginCharge -> CancelCharge (ball must NOT be spent)
            var c1 = adapter.RequestBeginCharge();
            Require(c1.kind == RackRushInput.BeginCharge && presenter.Phase == RackRushPhase.Charging, "entered Charging");
            driver.StepSimulation(0.25f);
            Require(driver.Charge01 > 0.1f, "charge bar advanced");
            var c2 = adapter.RequestCancelCharge();
            Require(c2.kind == RackRushInput.CancelCharge && presenter.Phase == RackRushPhase.Ready, "canceled back to Ready");
            Require(driver.BallsRemainingInRack == 5 && driver.ShotsAttempted == 0 && driver.Charge01 == 0f, "cancel did not spend ball");

            // 3. BeginCharge -> Release -> Flight -> ShotResolved -> WaitingForBall -> BallReady
            adapter.RequestBeginCharge();
            driver.StepSimulation(0.35f);
            var c3 = adapter.RequestRelease();
            Require(c3.kind == RackRushInput.Release && presenter.Phase == RackRushPhase.Flight, "entered Flight");
            Require(driver.BallsRemainingInRack == 4 && driver.ShotsAttempted == 1, "ball spent on release");

            // Step through 1.35s (> 78 ticks @ 60Hz) to resolve shot
            for (int i = 0; i < 27; i++) driver.StepSimulation(0.05f);
            Require(presenter.TotalScore == 2 && driver.ShotsMade == 1, "scored +2 on swish");
            Require(presenter.Phase == RackRushPhase.WaitingForBall && driver.FeedRemainingSeconds > 0f, "entered WaitingForBall feed delay");

            // Step through ball feed delay (0.90s)
            for (int i = 0; i < 18; i++) driver.StepSimulation(0.05f);
            Require(presenter.Phase == RackRushPhase.Ready && driver.FeedRemainingSeconds == 0f, "BallReady returned to Ready");

            // 4. Pause (timer frozen!) -> Resume -> App background safety
            int ticksBeforePause = driver.RemainingTicks;
            adapter.RequestPause();
            Require(driver.IsPaused, "paused");
            driver.StepSimulation(2.0f);
            Require(driver.RemainingTicks == ticksBeforePause, "timer frozen while paused");
            adapter.RequestResume();
            Require(!driver.IsPaused, "resumed");
            driver.StepSimulation(0.5f);
            Require(driver.RemainingTicks < ticksBeforePause, "timer ticks after resume");

            // Background while charging cancels charge + pauses automatically
            adapter.RequestBeginCharge();
            Require(presenter.Phase == RackRushPhase.Charging, "charging before background");
            adapter.HandleAppBackgrounded();
            Require(driver.IsPaused && !adapter.IsHoldingCharge && presenter.Phase == RackRushPhase.Ready, "background canceled charge and paused");

            // 5. Quit to menu
            driver.QuitToMenu();
            Require(driver.IsInMenu && !driver.InteractiveModeActive, "quit to menu");

            // 6. Consecutive Retry (runId increments to 2, zero residue from run 1)
            driver.RetryInteractiveRun();
            Require(presenter.ActiveRunId == 2, "retry incremented runId to 2");
            Require(presenter.TotalScore == 0 && driver.ShotsAttempted == 0 && driver.ShotsMade == 0 &&
                    driver.BallsRemainingInRack == 5 && driver.RemainingTicks == 1800,
                "retry completely reset score, shots, rack, and timer");

            // 7. Run timer to 0 -> Result page visible
            for (int i = 0; i < 31; i++) driver.StepSimulation(1.0f);
            Require(presenter.Phase == RackRushPhase.Finished && driver.IsResultVisible, "result page shown on RunEnded");

            Debug.Log("[AiBA][UNI-03] PASS Start/Charge/Cancel/Release/WaitingForBall/Pause/Background/Quit/Retry/Result flow");
        }

        private static void Require(bool predicate, string name)
        {
            if (!predicate)
                throw new InvalidOperationException("[AiBA][UNI-03] " + name);
        }
    }
}
