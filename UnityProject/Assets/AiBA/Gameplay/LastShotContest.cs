using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum LastShotContestResult { None, Pressured, Blocked }

    public readonly struct LastShotContestReaction
    {
        public const double ChargeCueSeconds = .59;
        private const double JumpSeconds = .95;
        private readonly double cueTime;
        private readonly double jumpTime;
        private readonly double raisedHands;

        public LastShotContestReaction(double time, double distance, double jumpRoll, double delayRoll)
        {
            cueTime = time;
            bool jumps = distance <= 3.0 && jumpRoll < .78;
            jumpTime = jumps ? time + .08 + .20 * Math.Clamp(delayRoll, 0, 1) : double.PositiveInfinity;
            raisedHands = jumps ? 0 : distance > 3.0 ? .9 : 1.0;
        }

        private double HandsAt(double time) => Math.Max(0, raisedHands - Math.Max(0, time - cueTime) * .6);

        public double JumpHeight(double time)
        {
            double age = time - jumpTime;
            return age >= 0 && age < JumpSeconds ? .55 * Math.Sin(age / JumpSeconds * Math.PI) : 0;
        }

        public double ArmLift(double time)
        {
            double age = time - jumpTime;
            if (age < 0 || age >= JumpSeconds)
                return Math.Min(1, Math.Max(0, (time - cueTime) / .12)) * HandsAt(time);
            return Math.Clamp((JumpSeconds - age) / .16, 0, 1);
        }

        // The authored web window is most effective .22 seconds after the defender leaves the floor.
        public double Rise(double time)
        {
            double age = time - jumpTime;
            return age >= 0 && age < JumpSeconds
                ? 1 - Math.Clamp(Math.Abs(age - .22) / .40, 0, 1) : .45 * HandsAt(time);
        }
    }

    public static class LastShotContest
    {
        public static double Strength(double distance, double rise)
        {
            return (1 - Math.Clamp((distance - 1.35) / .55, 0, 1)) * (.45 + .55 * Math.Clamp(rise, 0, 1));
        }

        public static BallFlight Resolve(BallFlight original, BallLaunch launch, CourtPoint origin,
            double strength, double roll, out LastShotContestResult result)
        {
            result = LastShotContestResult.None;
            var velocity = launch.Velocity;
            double side = roll < .5 ? -1 : 1;
            if (strength >= .72)
            {
                result = LastShotContestResult.Blocked;
                for (int i = 0; i < 3; i++)
                {
                    double scale = .44 - .08 * i;
                    var attempt = IndoorBallFlight.Simulate(origin, new CourtPoint
                    {
                        x = velocity.x * scale + side * 1.5,
                        y = velocity.y * scale * .52,
                        z = velocity.z * scale
                    }, default);
                    if (!attempt.Made) return attempt;
                }

                return IndoorBallFlight.Simulate(origin, new CourtPoint { x = side * 1.5, y = -1 }, default);
            }

            if (strength < .38 || roll >= strength || original.Outcome == ShotOutcome.Air)
                return original;

            // Search for a nearby physical trajectory with the downgraded result.
            bool preserveMake = original.Outcome == ShotOutcome.Swish;
            for (int i = 1; i <= 12; i++)
            {
                var changed = velocity;
                changed.x += side * (.08 * i);
                var candidate = IndoorBallFlight.Simulate(origin, changed, launch.Spin);
                bool wanted = preserveMake ? candidate.Made && candidate.Outcome != ShotOutcome.Swish
                    : original.Outcome == ShotOutcome.RimOut ? candidate.Outcome == ShotOutcome.Air : !candidate.Made;
                if (!wanted) continue;
                result = LastShotContestResult.Pressured;
                return candidate;
            }
            return original;
        }
    }
}
