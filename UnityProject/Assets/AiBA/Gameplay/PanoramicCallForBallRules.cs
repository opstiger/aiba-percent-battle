// TT-07 pure-rules core: panoramic call-for-ball gesture, teammate pass and
// stance lock. Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Locked 1:1 to frozen web v2.49.16 (71d3509):
//   - src/modes/panoramic.js: queueNextBall / requestPass / visionStationary /
//     serveNextBall / updatePanoramic (stillTime, pass target follows player).
//   - src/vision.js: visionPanoramicPose (callLine / raised) + advanceVisionGesture
//     (240 ms hold, 280 ms max pose gap).
//   - src/rendering/motion.js: startPass / updPass / passCatchPointAt /
//     passFlightSeconds (PASS_FLIGHT_NORMAL) + RACK_PICKUP_SECONDS (.64).
//   - src/modes/rack-rush.js + src/gameplay/shots.js: panoramic shot resolves,
//     then afterPlayerLands(220 ms) queues the next ball.
//
// Web flow: after each panoramic shot lands, the next ball is NOT served
// automatically. In body-control mode the player must stop, raise one hand to
// face side and hold it; in touch mode the ball is served on demand. The ball
// then flies in from a sideline teammate (lerp + sin arc) and the player can
// shoot only once it is caught; the stance locks on the catch.
using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    /// <summary>
    /// Normalized [0..1] body frame, y down — the same frame Web MediaPipe pose
    /// landmarks use (vision.js visionPanoramicPose). The controller fills this
    /// from the Unity vision pipeline; the rules only test it, never the camera.
    /// </summary>
    public readonly struct PanoramicBodyFrame
    {
        public readonly bool HasBody;
        public readonly double NoseY;
        public readonly double ShoulderY;
        public readonly double ShoulderW;
        public readonly double BodyH;
        public readonly bool HasLeftWrist;
        public readonly double LeftWristX;
        public readonly double LeftWristY;
        public readonly bool HasRightWrist;
        public readonly double RightWristX;
        public readonly double RightWristY;

        public PanoramicBodyFrame(bool hasBody, double noseY, double shoulderY, double shoulderW, double bodyH,
            bool hasLeftWrist, double leftWristX, double leftWristY,
            bool hasRightWrist, double rightWristX, double rightWristY)
        {
            HasBody = hasBody;
            NoseY = noseY;
            ShoulderY = shoulderY;
            ShoulderW = shoulderW;
            BodyH = bodyH;
            HasLeftWrist = hasLeftWrist;
            LeftWristX = leftWristX;
            LeftWristY = leftWristY;
            HasRightWrist = hasRightWrist;
            RightWristX = rightWristX;
            RightWristY = rightWristY;
        }

        public static PanoramicBodyFrame Empty => new PanoramicBodyFrame(
            false, 0, 0, 0, 0, false, 0, 0, false, 0, 0);
    }

    /// <summary>
    /// Call-for-ball hold timer. Mirrors vision.js advanceVisionGesture exactly:
    /// the hand must stay raised continuously (pose gaps &lt;= 280 ms) for 240 ms.
    /// Update returns true on the frame the hold completes; the caller resets it
    /// only once the pass actually starts (Web resets call.start only when
    /// requestPass() succeeds).
    /// </summary>
    public sealed class CallForBallHold
    {
        private long startMs;
        private long lastPoseMs;

        public double Progress01 { get; private set; }

        public bool Update(long nowMs, bool canCall, bool raised)
        {
            if (!canCall || !raised)
            {
                Reset();
                return false;
            }
            if (startMs == 0 || nowMs - lastPoseMs > PanoramicCallForBallRules.MaxPoseGapMilliseconds)
                startMs = nowMs;
            lastPoseMs = nowMs;
            Progress01 = Math.Min(1.0, (nowMs - startMs) / (double)PanoramicCallForBallRules.CallHoldMilliseconds);
            return nowMs - startMs >= PanoramicCallForBallRules.CallHoldMilliseconds;
        }

        public void Reset()
        {
            startMs = 0;
            lastPoseMs = 0;
            Progress01 = 0;
        }
    }

    /// <summary>
    /// Still timer. Mirrors panoramic.js updatePanoramic: stillTime accumulates
    /// while the player is not walking and is capped at the settle threshold.
    /// </summary>
    public sealed class SettleTimer
    {
        public double StillSeconds { get; private set; }

        public bool IsSettled => StillSeconds >= PanoramicCallForBallRules.GestureSettleSeconds;

        public void Step(double dtSeconds, bool walking)
        {
            if (dtSeconds <= 0) return;
            StillSeconds = walking
                ? 0.0
                : Math.Min(PanoramicCallForBallRules.GestureSettleSeconds, StillSeconds + dtSeconds);
        }

        public void Reset() => StillSeconds = 0;
    }

    public static class PanoramicCallForBallRules
    {
        // visionStationary(): stillTime >= GESTURE_SETTLE_SECONDS (.16).
        public const double GestureSettleSeconds = 0.16;
        // advanceVisionGesture(): VISION_PANO_CALL_MS = 240.
        public const int CallHoldMilliseconds = 240;
        // advanceVisionGesture(): VISION_PANO_MAX_POSE_GAP_MS = 280.
        public const int MaxPoseGapMilliseconds = 280;
        // visionPanoramicPose(): callLine = noseY + bodyH * .045.
        public const double CallLineOffsetBodyHeight = 0.045;
        // motion.js PASS_FLIGHT_NORMAL: clamp(.3 + dist * .045, .4, .75).
        public const double PassFlightBaseSeconds = 0.3;
        public const double PassFlightPerMeterSeconds = 0.045;
        public const double PassFlightMinSeconds = 0.4;
        public const double PassFlightMaxSeconds = 0.75;
        // updPass(): y += sin(k*PI) * (from.y >= 1.6 ? .16 : .32).
        public const double PassArcHeightMeters = 0.32;
        public const double PassArcHeightHighThrowMeters = 0.16;
        public const double PassHighThrowFromY = 1.6;
        // passCatchPointAt(): pos - facingDir * .25, y = EYE + eyeDip + jump - .3.
        public const double CatchBehindMeters = 0.25;
        // Web EYE is the camera eye height (~1.6 m); Unity has no EYE constant, so
        // the catch height is locked as EYE - .3 = 1.48 m (chest height, where the
        // held ball sits). Corrected 2026-12-07: the original 1.30 assumed EYE
        // ~1.6, but web EYE is 1.78 (src/data/game-config.js:18), so 1.78 - .3
        // = 1.48. Web truth varies with eyeDip/jump (motion.js:1999-2001);
        // 1.48 is the upright, grounded reference. The controller refines it
        // from the held-ball anchor when one exists.
        public const double CatchHeightMeters = 1.48;
        // Sideline teammate passer, following TT-05's assumed-point convention
        // (side 1.6 m, behind 1.0 m, hand height 1.25 m — motion.js falls back
        // to V3(passer.x, 1.25, passer.z) when no hand position is available).
        // The passer point is relative to the player: outward from the hoop
        // (sideline side) + behind the facing direction.
        public const double PasserHeightMeters = 1.25;
        public const double PasserSideMeters = 1.6;
        public const double PasserBehindMeters = 1.0;
        // shots.js panoramic branch: afterPlayerLands(220, queueNextBall).
        public const double NextBallDelaySeconds = 0.22;
        // updatePanoramic(): walking iff |diff| > .012 && speedRad > .08.
        public const double WalkAngleThresholdRad = 0.012;
        public const double WalkSpeedThresholdRadPerSec = 0.08;
        // Hoop centre (GameModeRules / PanoramicArcController: HOOP (0, 3.05, -8)).
        public const double HoopX = 0.0;
        public const double HoopZ = -8.0;

        /// <summary>
        /// Web visionPanoramicPose call line: noseY + bodyH * .045. The line sits
        /// just below the nose — "hand raised to face side".
        /// </summary>
        public static double CallLineY(PanoramicBodyFrame frame) =>
            frame.NoseY + frame.BodyH * CallLineOffsetBodyHeight;

        /// <summary>
        /// Web visionPanoramicPose raised test: either wrist (MediaPipe landmarks
        /// 15/16, visibility &gt;= .50) at or above the call line. One hand suffices.
        /// </summary>
        public static bool IsHandRaised(PanoramicBodyFrame frame)
        {
            if (!frame.HasBody) return false;
            double line = CallLineY(frame);
            return (frame.HasLeftWrist && frame.LeftWristY <= line)
                || (frame.HasRightWrist && frame.RightWristY <= line);
        }

        /// <summary>
        /// Web updatePanoramic walking test, applied to the arc angle delta the
        /// controller observes between frames.
        /// </summary>
        public static bool IsWalking(double angleDeltaRad, double dtSeconds) =>
            Math.Abs(angleDeltaRad) > WalkAngleThresholdRad
            && dtSeconds > 1e-4
            && Math.Abs(angleDeltaRad) / dtSeconds > WalkSpeedThresholdRadPerSec;

        /// <summary>motion.js passFlightSeconds: clamp(.3 + dist * .045, .4, .75).</summary>
        public static double PassFlightSeconds(double distanceMeters) =>
            Math.Max(PassFlightMinSeconds,
                Math.Min(PassFlightMaxSeconds,
                    PassFlightBaseSeconds + distanceMeters * PassFlightPerMeterSeconds));

        /// <summary>updPass arc height: .32 normally, .16 when thrown from high.</summary>
        // Renamed 2026-12-07: the method shared its name with the const above
        // (CS0102, compile-blocking — the tracker "PassArcHeightMeters 重名" and
        // the GRK-23 verification failure). Callers updated in PanoramicCallForBallCheck.cs.
        public static double PassArcHeightForThrow(double fromY) =>
            fromY >= PassHighThrowFromY ? PassArcHeightHighThrowMeters : PassArcHeightMeters;

        /// <summary>
        /// Facing angle whose direction (sin, cos) points from the player at the
        /// hoop — the same convention as Web faceTo(pos, HOOP).
        /// </summary>
        public static double FacingTowardHoopRad(CourtPoint playerPos) =>
            Math.Atan2(HoopX - playerPos.x, HoopZ - playerPos.z);

        /// <summary>
        /// motion.js passCatchPointAt: 0.25 m behind the body centre (relative to
        /// facing), at chest height. The ball arrives where the hands meet it.
        /// </summary>
        public static CourtPoint CatchPoint(CourtPoint playerPos, double facingRad) =>
            new CourtPoint
            {
                x = playerPos.x - Math.Sin(facingRad) * CatchBehindMeters,
                y = CatchHeightMeters,
                z = playerPos.z - Math.Cos(facingRad) * CatchBehindMeters
            };

        /// <summary>
        /// Sideline teammate passer point: 1.6 m outward from the hoop (sideline
        /// side), 1.0 m behind the facing direction, hand height 1.25 m. There is
        /// no passer character in the Unity scene yet (Web has passer.g); this is
        /// the assumed point TT-05 established for the opponent pass, mirrored
        /// for the player. Codex/AGY can parent a real passer figure here later.
        /// </summary>
        public static CourtPoint PasserPoint(CourtPoint playerPos, double facingRad)
        {
            double dx = playerPos.x - HoopX;
            double dz = playerPos.z - HoopZ;
            double len = Math.Sqrt(dx * dx + dz * dz);
            double outwardX = len > 1e-6 ? dx / len : 0.0;
            double outwardZ = len > 1e-6 ? dz / len : 1.0;
            return new CourtPoint
            {
                x = playerPos.x + outwardX * PasserSideMeters - Math.Sin(facingRad) * PasserBehindMeters,
                y = PasserHeightMeters,
                z = playerPos.z + outwardZ * PasserSideMeters - Math.Cos(facingRad) * PasserBehindMeters
            };
        }

        /// <summary>
        /// updPass interpolation: linear lerp plus a sin arc. k in [0, 1].
        /// </summary>
        public static CourtPoint PassPosition(CourtPoint from, CourtPoint to, double k)
        {
            double clamped = k < 0 ? 0 : (k > 1 ? 1 : k);
            return new CourtPoint
            {
                x = from.x + (to.x - from.x) * clamped,
                y = from.y + (to.y - from.y) * clamped
                    + Math.Sin(clamped * Math.PI) * PassArcHeightForThrow(from.y),
                z = from.z + (to.z - from.z) * clamped
            };
        }
    }
}
