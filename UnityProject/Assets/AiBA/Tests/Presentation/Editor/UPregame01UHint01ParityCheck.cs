using System;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// G2 automated EditMode parity gate for U-PREGAME-01 and U-HINT-01.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UPregame01UHint01ParityCheck.Run
    /// </summary>
    public static class UPregame01UHint01ParityCheck
    {
        [MenuItem("AiBA/Verify/U-PREGAME-01 + U-HINT-01 G2 Parity Check")]
        public static void Run()
        {
            VerifyHintLifetimeAndPersistence();
            VerifyPregameShowAndSkip();

            Debug.Log("[AiBA][G2][U-PREGAME-01/U-HINT-01] PASS: all G2 automated parity checks passed");
        }

        private static void VerifyHintLifetimeAndPersistence()
        {
            var go = new GameObject("VerifyHintLifetime");
            GameObject goRestart = null;
            try
            {
                var onboard = go.AddComponent<AiBAModeInfoAndOnboardUI>();
                onboard.ResetOnboarding();

                Require(!onboard.IsHintDone, "IsHintDone should be false after ResetOnboarding");
                Require(Mathf.Abs(onboard.BottomHintAlpha - 1f) < 1e-4f, "BottomHintAlpha should be 1.0 before learned");

                // Simulate two consecutive frames while canShoot=true, charging=false: TipUntil must NOT reset!
                onboard.Tick(GameModeKind.RackRushSpeed100, true, true, false, 0);
                Require(onboard.IsTipVisible, "Hold tip should become visible on first Tick");
                float firstTipUntil = onboard.TipUntil;

                onboard.Tick(GameModeKind.RackRushSpeed100, true, true, false, 0);
                Require(Mathf.Abs(onboard.TipUntil - firstTipUntil) < 1e-5f,
                    $"TipUntil must not reset every frame ({firstTipUntil} -> {onboard.TipUntil})");

                // D-01: 1st successful shot keeps hint visible; 2nd successful shot dismisses & persists.
                onboard.RecordSuccessfulShot();
                Require(!onboard.IsHintDone && onboard.SuccessfulShots == 1,
                    $"Expected IsHintDone=false after 1st success (count={onboard.SuccessfulShots})");

                onboard.RecordSuccessfulShot();
                Require(onboard.IsHintDone && onboard.SuccessfulShots == 2,
                    $"Expected IsHintDone=true after 2nd success (count={onboard.SuccessfulShots})");

                // Cross-restart persistence check
                goRestart = new GameObject("VerifyHintRestart");
                var restarted = goRestart.AddComponent<AiBAModeInfoAndOnboardUI>();
                Require(restarted.IsHintDone, "IsHintDone should persist across restart");
                Require(restarted.BottomHintAlpha == 0f, $"Restarted BottomHintAlpha should be 0, got {restarted.BottomHintAlpha}");

                restarted.ResetOnboarding();
            }
            finally
            {
                if (goRestart != null) UnityEngine.Object.DestroyImmediate(goRestart);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyPregameShowAndSkip()
        {
            var go = new GameObject("VerifyPregameShow");
            try
            {
                var driver = go.AddComponent<TrainingGymRackRushDriver>();
                var pops = go.AddComponent<WebParityMatchPopsController>();
                var show = go.AddComponent<AiBAPregameShowController>();

                // 1. Both RackRushClassic & RackRushSpeed100 enter PregamePhase.Show (~6.0s) and transition to Countdown
                GameModeKind[] modes = { GameModeKind.RackRushClassic, GameModeKind.RackRushSpeed100 };
                for (int i = 0; i < modes.Length; i++)
                {
                    show.BeginForTest(modes[i]);
                    Require(show.Phase == AiBAPregameShowController.PregamePhase.Show,
                        $"Expected Show phase for {modes[i]}, got {show.Phase}");
                    Require(Mathf.Abs(show.ActiveShowDuration - 6.0f) <= 0.6f,
                        $"Pregame duration {show.ActiveShowDuration} outside 10% of 6.0s");
                    Require(driver.IsPregameLocked, $"Driver should be pregame-locked during {modes[i]} Show");

                    show.TickForTest(6.05f);
                    Require(show.Phase == AiBAPregameShowController.PregamePhase.Countdown,
                        $"Expected Countdown phase after 6.05s for {modes[i]}, got {show.Phase}");
                    Require(pops.IsCountdownActive, $"Countdown 3-2-1 should be active for {modes[i]}");

                    show.TickForTest(2.5f);
                    Require(show.Phase == AiBAPregameShowController.PregamePhase.Idle,
                        $"Expected Idle phase after countdown finishes for {modes[i]}, got {show.Phase}");
                    Require(!driver.IsPregameLocked, $"Driver should unlock after countdown finishes for {modes[i]}");
                }

                // 2. SkipShow immediately ends Show & unlocks input within < 1s
                show.BeginForTest(GameModeKind.RackRushSpeed100);
                show.TickForTest(0.5f);
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Show && driver.IsPregameLocked,
                    "Expected Show locked before skip");
                show.SkipShow();
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Idle && !driver.IsPregameLocked,
                    "SkipShow must immediately return to Idle and unlock input");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Require(bool cond, string message)
        {
            if (!cond) throw new InvalidOperationException("[AiBA][G2][U-PREGAME-01/U-HINT-01] FAIL: " + message);
        }
    }
}
