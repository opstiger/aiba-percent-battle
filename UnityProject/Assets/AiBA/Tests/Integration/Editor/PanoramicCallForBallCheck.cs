// TT-07 EditMode check: PanoramicCallForBallRules + ClassicRackRush panoramic
// serve gate + station lock + RackRushSession passthroughs.
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Headless editor check; no scene or device is required. Follows the repo's
// existing check convention (static Run() + Require + Debug.Log PASS, same as
// ClassicRackRushCheck / ThreePointTournamentBracketCheck): this project has
// no NUnit tests, so these checks are plain static entry points run from the
// editor, not [Test] methods.
//
// Locked against frozen web v2.49.16: src/modes/panoramic.js (queueNextBall /
// requestPass / visionStationary / serveNextBall / updatePanoramic),
// src/vision.js (visionPanoramicPose callLine / raised + advanceVisionGesture
// 240 ms hold / 280 ms max pose gap), src/rendering/motion.js (startPass /
// updPass / passCatchPointAt / passFlightSeconds / RACK_PICKUP_SECONDS .64).
// The Unity controller (PanoramicCallForBallController, Presentation) is NOT
// covered here — it is a MonoBehaviour driven by the scene; its rules surface
// is this file's subject, and its wiring is verified by Codex/AGY on device.
using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class PanoramicCallForBallCheck
    {
        public static void Run()
        {
            VerifyConstants();
            VerifyHandRaised();
            VerifyHoldMachine();
            VerifyPassFlight();
            VerifyPassArcHeight();
            VerifyCatchAndPasserPoints();
            VerifyStillTimerAndWalking();
            VerifyRulesGate();
            VerifySessionPassthrough();
            Debug.Log("[AiBA][TT-07] PASS PanoramicCallForBallRules + panoramic serve gate + station lock: call-line gesture, 240ms hold, pass flight, catch/passer points, driven serve, station lock, session passthrough");
        }

        // ---- Web-locked constants ----

        private static void VerifyConstants()
        {
            Require(Math.Abs(PanoramicCallForBallRules.GestureSettleSeconds - 0.16) < 1e-9, "settle threshold is GESTURE_SETTLE_SECONDS (.16)");
            Require(PanoramicCallForBallRules.CallHoldMilliseconds == 240, "call hold is VISION_PANO_CALL_MS (240)");
            Require(PanoramicCallForBallRules.MaxPoseGapMilliseconds == 280, "max pose gap is VISION_PANO_MAX_POSE_GAP_MS (280)");
            Require(Math.Abs(PanoramicCallForBallRules.CallLineOffsetBodyHeight - 0.045) < 1e-9, "call line is noseY + bodyH * .045");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightBaseSeconds - 0.3) < 1e-9, "pass flight base is .3");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightPerMeterSeconds - 0.045) < 1e-9, "pass flight per metre is .045");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightMinSeconds - 0.4) < 1e-9, "pass flight min is .4");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightMaxSeconds - 0.75) < 1e-9, "pass flight max is .75");
            Require(Math.Abs(PanoramicCallForBallRules.PassArcHeightMeters - 0.32) < 1e-9, "pass arc height is .32");
            Require(Math.Abs(PanoramicCallForBallRules.PassArcHeightHighThrowMeters - 0.16) < 1e-9, "high-throw pass arc height is .16");
            Require(Math.Abs(PanoramicCallForBallRules.CatchBehindMeters - 0.25) < 1e-9, "catch point is .25m behind the body");
            Require(Math.Abs(PanoramicCallForBallRules.CatchHeightMeters - 1.48) < 1e-9, "catch height is EYE - .3 = 1.48m");
            Require(Math.Abs(PanoramicCallForBallRules.PasserHeightMeters - 1.25) < 1e-9, "passer hand height is 1.25m");
            Require(Math.Abs(PanoramicCallForBallRules.NextBallDelaySeconds - 0.22) < 1e-9, "next ball delay is afterPlayerLands 220ms");
            Require(Math.Abs(PanoramicCallForBallRules.WalkAngleThresholdRad - 0.012) < 1e-9, "walking angle threshold is .012 rad");
            Require(Math.Abs(PanoramicCallForBallRules.WalkSpeedThresholdRadPerSec - 0.08) < 1e-9, "walking speed threshold is .08 rad/s");
        }

        // ---- Hand-raised gesture (vision.js visionPanoramicPose) ----

        private static PanoramicBodyFrame FrameWithWrists(double leftY, double rightY)
        {
            // noseY .23, shoulderY .35, bodyH .27 -> call line = .23 + .27 * .045.
            return new PanoramicBodyFrame(
                true, 0.23, 0.35, 0.30, 0.27,
                true, 0.40, leftY,
                true, 0.60, rightY);
        }

        private static void VerifyHandRaised()
        {
            double line = PanoramicCallForBallRules.CallLineY(FrameWithWrists(0.5, 0.5));
            Require(Math.Abs(line - 0.24215) < 1e-9, "call line is noseY + bodyH * .045 (0.24215)");
            Require(!PanoramicCallForBallRules.IsHandRaised(FrameWithWrists(0.5, 0.5)), "both wrists below the line is not raised");
            Require(PanoramicCallForBallRules.IsHandRaised(FrameWithWrists(0.20, 0.5)), "left wrist above the line is raised");
            Require(PanoramicCallForBallRules.IsHandRaised(FrameWithWrists(0.5, 0.24)), "right wrist above the line is raised");
            Require(PanoramicCallForBallRules.IsHandRaised(FrameWithWrists(0.24215, 0.5)), "wrist exactly on the line is raised");
            Require(!PanoramicCallForBallRules.IsHandRaised(PanoramicBodyFrame.Empty), "no body frame is never raised");
            var oneWrist = new PanoramicBodyFrame(
                true, 0.23, 0.35, 0.30, 0.27,
                false, 0, 0,
                true, 0.60, 0.20);
            Require(PanoramicCallForBallRules.IsHandRaised(oneWrist), "one raised wrist suffices when the other is missing");
        }

        // ---- Hold machine (vision.js advanceVisionGesture) ----

        private static void VerifyHoldMachine()
        {
            var hold = new CallForBallHold();
            Require(!hold.Update(1000, true, true), "hold does not fire on the first raised frame");
            Require(Math.Abs(hold.Progress01 - 0.0) < 1e-9, "hold progress is 0 at the start");
            Require(!hold.Update(1120, true, true), "hold does not fire at 120ms");
            Require(Math.Abs(hold.Progress01 - 0.5) < 1e-9, "hold progress is 0.5 at 120ms");
            Require(hold.Update(1240, true, true), "hold fires at exactly 240ms");
            Require(Math.Abs(hold.Progress01 - 1.0) < 1e-9, "hold progress caps at 1.0");

            // A pose gap over 280 ms restarts the hold from the new frame.
            var gapped = new CallForBallHold();
            Require(!gapped.Update(2000, true, true), "gapped hold starts");
            Require(!gapped.Update(2120, true, true), "gapped hold at 120ms");
            Require(!gapped.Update(2500, true, true), "a 380ms pose gap restarts the hold");
            Require(Math.Abs(gapped.Progress01 - 0.0) < 1e-9, "progress resets after a pose gap");
            Require(gapped.Update(2740, true, true), "restarted hold fires 240ms after the gap frame");

            // Dropping the hand, or losing the call window, resets the hold.
            var dropped = new CallForBallHold();
            dropped.Update(3000, true, true);
            dropped.Update(3120, true, true);
            Require(!dropped.Update(3180, true, false), "lowering the hand resets the hold");
            Require(Math.Abs(dropped.Progress01 - 0.0) < 1e-9, "progress is 0 after lowering the hand");
            Require(!dropped.Update(3300, false, true), "no call window means no hold progress");
            dropped.Reset();
            Require(Math.Abs(dropped.Progress01 - 0.0) < 1e-9, "explicit reset clears progress");
        }

        // ---- Pass flight (motion.js passFlightSeconds / updPass) ----

        private static void VerifyPassFlight()
        {
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightSeconds(0.0) - 0.4) < 1e-9, "zero-distance pass still takes .4s");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightSeconds(2.0) - 0.4) < 1e-9, "2m pass takes .4s (clamped)");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightSeconds(5.0) - 0.525) < 1e-9, "5m pass takes .525s");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightSeconds(12.0) - 0.75) < 1e-9, "12m pass takes .75s (clamped)");
            Require(Math.Abs(PanoramicCallForBallRules.PassFlightSeconds(2.3505) - 0.4058) < 1e-3, "left-corner pass (2.3505m) takes .4058s");

            var from = new CourtPoint { x = 0, y = 1.25, z = 2.55 };
            var to = new CourtPoint { x = 0, y = 1.48, z = 0.20 };
            var start = PanoramicCallForBallRules.PassPosition(from, to, 0.0);
            Require(Math.Abs(start.x - 0.0) < 1e-9 && Math.Abs(start.y - 1.25) < 1e-9 && Math.Abs(start.z - 2.55) < 1e-9, "pass starts at the passer point");
            var end = PanoramicCallForBallRules.PassPosition(from, to, 1.0);
            Require(Math.Abs(end.x - 0.0) < 1e-9 && Math.Abs(end.y - 1.48) < 1e-9 && Math.Abs(end.z - 0.20) < 1e-9, "pass ends at the catch point");
            var mid = PanoramicCallForBallRules.PassPosition(from, to, 0.5);
            Require(Math.Abs(mid.y - (1.365 + 0.32)) < 1e-9, "mid-pass height is the lerp plus the .32m sin arc");
            Require(Math.Abs(mid.z - 1.375) < 1e-9, "mid-pass z is the lerp midpoint");
            var clamped = PanoramicCallForBallRules.PassPosition(from, to, 1.5);
            Require(Math.Abs(clamped.z - 0.20) < 1e-9, "k above 1 clamps to the catch point");
        }

        private static void VerifyPassArcHeight()
        {
            Require(Math.Abs(PanoramicCallForBallRules.PassArcHeightForThrow(1.25) - 0.32) < 1e-9, "low throw arcs .32m");
            Require(Math.Abs(PanoramicCallForBallRules.PassArcHeightForThrow(1.6) - 0.16) < 1e-9, "throw from 1.6m arcs .16m");
            Require(Math.Abs(PanoramicCallForBallRules.PassArcHeightForThrow(2.0) - 0.16) < 1e-9, "high throw arcs .16m");
        }

        // ---- Catch + passer points (motion.js passCatchPointAt) ----

        private static void VerifyCatchAndPasserPoints()
        {
            var topOfKey = new CourtPoint { x = 0, y = 0, z = -0.05 };
            double facingTop = PanoramicCallForBallRules.FacingTowardHoopRad(topOfKey);
            Require(Math.Abs(facingTop - Math.PI) < 1e-9, "top-of-key facing points at the hoop (PI)");
            var catchTop = PanoramicCallForBallRules.CatchPoint(topOfKey, facingTop);
            Require(Math.Abs(catchTop.x - 0.0) < 1e-9 && Math.Abs(catchTop.y - 1.48) < 1e-9 && Math.Abs(catchTop.z - 0.20) < 1e-9, "top-of-key catch is (0, 1.48, 0.20)");
            var passerTop = PanoramicCallForBallRules.PasserPoint(topOfKey, facingTop);
            Require(Math.Abs(passerTop.x - 0.0) < 1e-9 && Math.Abs(passerTop.y - 1.25) < 1e-9 && Math.Abs(passerTop.z - 2.55) < 1e-9, "top-of-key passer is (0, 1.25, 2.55)");

            var leftCorner = new CourtPoint { x = -7.2, y = 0, z = -6.15 };
            double facingCorner = PanoramicCallForBallRules.FacingTowardHoopRad(leftCorner);
            var catchCorner = PanoramicCallForBallRules.CatchPoint(leftCorner, facingCorner);
            Require(Math.Abs(catchCorner.x - (-7.4421)) < 1e-3 && Math.Abs(catchCorner.y - 1.48) < 1e-9 && Math.Abs(catchCorner.z - (-6.0878)) < 1e-3, "left-corner catch is (-7.4421, 1.48, -6.0878)");
            var passerCorner = PanoramicCallForBallRules.PasserPoint(leftCorner, facingCorner);
            Require(Math.Abs(passerCorner.x - (-9.7182)) < 1e-3 && Math.Abs(passerCorner.y - 1.25) < 1e-9 && Math.Abs(passerCorner.z - (-5.5030)) < 1e-3, "left-corner passer is (-9.7182, 1.25, -5.5030)");
        }

        // ---- Still timer + walking test (panoramic.js updatePanoramic) ----

        private static void VerifyStillTimerAndWalking()
        {
            var timer = new SettleTimer();
            Require(!timer.IsSettled, "still timer starts unsettled");
            timer.Step(0.10, false);
            Require(!timer.IsSettled, "0.10s still is not settled");
            timer.Step(0.10, false);
            Require(timer.IsSettled, "0.20s still is settled (cap .16)");
            Require(Math.Abs(timer.StillSeconds - 0.16) < 1e-9, "still time caps at .16");
            timer.Step(0.05, true);
            Require(!timer.IsSettled && Math.Abs(timer.StillSeconds - 0.0) < 1e-9, "walking resets the still timer");

            Require(PanoramicCallForBallRules.IsWalking(0.02094, 1.0 / 60.0), "one full-speed tick (0.02094 rad) counts as walking");
            Require(!PanoramicCallForBallRules.IsWalking(0.005, 1.0 / 60.0), "a sub-threshold angle delta is not walking");
            Require(!PanoramicCallForBallRules.IsWalking(0.05, 1.0), "a slow 0.05 rad/s drift is not walking");
        }

        // ---- Rules gate on ClassicRackRush ----

        private static ClassicRackRush NewPanoramicMatch() =>
            new ClassicRackRush(
                new RackRushShotSettings(new CourtPoint { y = 2.6, z = -.96 }, .78 + 7.04 * .062, 74, 120, 8),
                ShotDifficulty.Normal, 2024, GameModeKind.Panoramic);

        private static RackRushCommand Command(long runId, long sequence, int tick, RackRushInput kind) =>
            new RackRushCommand { runId = runId, sequence = sequence, tick = tick, kind = kind };

        private static void AdvanceTicks(ClassicRackRush match, int ticks)
        {
            for (int i = 0; i < ticks; i++) match.Advance();
        }

        private static void ShootBall(ClassicRackRush match, long runId)
        {
            Require(match.TryApply(Command(runId, 2, match.Tick, RackRushInput.BeginCharge)), "begin charge on the held ball");
            Require(match.TryApply(Command(runId, 3, match.Tick, RackRushInput.Release)), "release queues the shot");
            AdvanceTicks(match, 6);
            Require(match.ReleasePending == false && match.BallInFlight, "shot launched after the release delay");
        }

        private static void VerifyRulesGate()
        {
            // No flag: the old behaviour is untouched — ball 1 is served at start.
            var plain = NewPanoramicMatch();
            Require(plain.TryApply(Command(1, 1, 0, RackRushInput.Start)), "undriven panoramic run starts");
            Require(plain.HasHeldBall, "undriven run serves ball 1 at start");
            Require(!plain.PanoramicCallForBallDriven, "driven flag defaults to false");
            Require(!plain.PanoramicStationLocked, "station lock defaults to false");

            // Flag on before start: BeginLevel skips the first auto-serve.
            var driven = NewPanoramicMatch();
            driven.PanoramicCallForBallDriven = true;
            Require(driven.TryApply(Command(1, 1, 0, RackRushInput.Start)), "driven panoramic run starts");
            Require(!driven.HasHeldBall, "driven run starts with no ball in hand");
            Require(driven.ServePanoramicBall(), "first ball is served on demand");
            Require(driven.HasHeldBall, "ball in hand after the on-demand serve");
            Require(!driven.ServePanoramicBall(), "serve refuses while a ball is already held");

            // Too early: right after a shot the pickup delay has not elapsed.
            ShootBall(driven, 1);
            Require(!driven.ServePanoramicBall(), "serve refuses while the pickup delay has not elapsed");
            AdvanceTicks(driven, 180);
            Require(!driven.HasHeldBall, "no auto-serve while driven, even after the pickup delay");
            Require(driven.ServePanoramicBall(), "serve succeeds after the pickup delay");
            Require(driven.HasHeldBall, "ball 2 in hand after the on-demand serve");

            // Station lock freezes the arc; unlocking resumes it.
            var locked = NewPanoramicMatch();
            Require(locked.TryApply(Command(1, 1, 0, RackRushInput.Start)), "lock-test panoramic run starts");
            locked.Panoramic.SetSimulatedAngleDeg(45);
            AdvanceTicks(locked, 30);
            double moved = locked.Panoramic.CurrentAngleRad;
            Require(moved > 0.5, "arc walks toward the simulated 45-degree target while unlocked");
            locked.PanoramicStationLocked = true;
            double frozen = locked.Panoramic.CurrentAngleRad;
            AdvanceTicks(locked, 30);
            Require(Math.Abs(locked.Panoramic.CurrentAngleRad - frozen) < 1e-9, "station lock freezes the arc angle");
            locked.PanoramicStationLocked = false;
            AdvanceTicks(locked, 30);
            Require(locked.Panoramic.CurrentAngleRad > frozen + 0.1, "unlocking resumes the arc walk");

            // Reset clears the station lock (the driven flag is re-asserted per
            // frame by the controller, so Reset leaves it alone — TT-05 pattern).
            locked.PanoramicStationLocked = true;
            Require(locked.TryApply(Command(2, 1, 0, RackRushInput.Start)), "second run starts");
            Require(!locked.PanoramicStationLocked, "reset clears the station lock");

            // Wrong mode: the serve is Panoramic-only.
            var classic = new ClassicRackRush(
                new RackRushShotSettings(new CourtPoint { y = 2.6, z = -.96 }, .78 + 7.04 * .062, 74, 120, 8),
                ShotDifficulty.Normal, 2024, GameModeKind.RackRushClassic);
            Require(!classic.ServePanoramicBall(), "serve refuses outside Panoramic mode");
        }

        // ---- RackRushSession passthroughs ----

        private static void VerifySessionPassthrough()
        {
            var session = new RackRushSession(
                new RackRushShotSettings(new CourtPoint { y = 2.6, z = -.96 }, .78 + 7.04 * .062, 74, 120, 8),
                ShotDifficulty.Normal, 2024, GameModeKind.Panoramic);
            session.PanoramicCallForBallDriven = true;
            Require(session.PanoramicCallForBallDriven, "driven flag round-trips through the session");
            Require(session.TryApply(Command(1, 1, 0, RackRushInput.Start)), "session starts a panoramic run");
            Require(!session.HasHeldBall, "driven session run starts with no ball");
            Require(session.ServePanoramicBall(), "session serves on demand");
            Require(session.HasHeldBall, "session ball in hand after the on-demand serve");
            session.PanoramicStationLocked = true;
            Require(session.PanoramicStationLocked, "station lock round-trips through the session");
            session.PanoramicStationLocked = false;
            Require(!session.PanoramicStationLocked, "station lock clears through the session");
        }

        // ---- Helpers ----

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][TT-07] " + name);
        }
    }
}
