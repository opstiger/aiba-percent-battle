using System;
using System.Collections.Generic;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    /// <summary>Runtime state for a defender assigned to mark an off-ball teammate.</summary>
    public sealed class LastShotDefenderMotion
    {
        public bool Initialized { get; internal set; }
        public double X { get; internal set; }
        public double Z { get; internal set; }
        public double VelocityX { get; internal set; }
        public double VelocityZ { get; internal set; }
    }

    /// <summary>Ports the web squad's delayed, acceleration-limited off-ball marking.</summary>
    public static class LastShotDefensiveTracking
    {
        public const double ReactionDelaySeconds = 0.22;
        public const double MaximumMarkSpeedMetersPerSecond = 4.0;
        public const double AccelerationMetersPerSecondSquared = 7.5;
        public const double DefaultMarkGapMeters = 1.15;
        private const double ArriveSeconds = 0.18;

        public static bool ReactionComplete(double actorTime, double reactionStartTime, double reactionDelay)
        {
            return !double.IsNaN(reactionStartTime) && actorTime - reactionStartTime + 1e-9 >= Math.Max(0.0, reactionDelay);
        }

        public static CourtPoint Update(LastShotActorTrack defender, LastShotActorTrack markedActor,
            double actorTime, double deltaTime, CourtPoint hoop, LastShotDefenderMotion motion)
        {
            if (defender == null || markedActor == null || motion == null)
                throw new ArgumentNullException(defender == null ? nameof(defender) :
                    markedActor == null ? nameof(markedActor) : nameof(motion));

            CourtPoint current = defender.SamplePosition(actorTime);
            if (!motion.Initialized)
            {
                motion.X = current.x;
                motion.Z = current.z;
                motion.Initialized = true;
            }

            double dt = Math.Max(0.0, deltaTime);
            if (dt <= 1e-6) return new CourtPoint { x = motion.X, y = 0, z = motion.Z };

            // Web recordTrail/trailAt observes the marked teammate DEF_REACTION seconds earlier.
            CourtPoint seen = markedActor.SamplePosition(Math.Max(0.0, actorTime - ReactionDelaySeconds));
            return UpdateTowardMark(defender, current, seen, deltaTime, hoop, motion,
                defender.MarkGapMeters, MaximumMarkSpeedMetersPerSecond, AccelerationMetersPerSecondSquared);
        }

        public static CourtPoint UpdateTowardMark(LastShotActorTrack defender, CourtPoint currentPosition,
            CourtPoint markPosition, double deltaTime, CourtPoint hoop, LastShotDefenderMotion motion,
            double gapMeters, double maxSpeed, double acceleration)
        {
            if (defender == null || motion == null) throw new ArgumentNullException(defender == null ? nameof(defender) : nameof(motion));
            Initialize(motion, currentPosition);
            double dxToHoop = hoop.x - markPosition.x;
            double dzToHoop = hoop.z - markPosition.z;
            double hoopDistance = Math.Sqrt(dxToHoop * dxToHoop + dzToHoop * dzToHoop);
            if (hoopDistance < 1e-6) hoopDistance = 1.0;
            double gap = gapMeters > 0 ? gapMeters : DefaultMarkGapMeters;
            var target = new CourtPoint
            {
                x = markPosition.x + dxToHoop / hoopDistance * gap,
                z = markPosition.z + dzToHoop / hoopDistance * gap
            };
            return StepToward(motion, target, deltaTime, maxSpeed, acceleration);
        }

        public static CourtPoint UpdateTowardPoint(LastShotActorTrack actor, CourtPoint currentPosition,
            CourtPoint target, double deltaTime, LastShotDefenderMotion motion,
            double maxSpeed, double acceleration)
        {
            if (actor == null || motion == null) throw new ArgumentNullException(actor == null ? nameof(actor) : nameof(motion));
            Initialize(motion, currentPosition);
            return StepToward(motion, target, deltaTime, maxSpeed, acceleration);
        }

        public static CourtPoint Hold(LastShotActorTrack actor, CourtPoint position, LastShotDefenderMotion motion)
        {
            if (actor == null || motion == null) throw new ArgumentNullException(actor == null ? nameof(actor) : nameof(motion));
            Initialize(motion, position);
            motion.VelocityX = 0;
            motion.VelocityZ = 0;
            return new CourtPoint { x = motion.X, y = 0, z = motion.Z };
        }

        public static CourtPoint DecelerateToHold(LastShotDefenderMotion motion, double deltaTime, double acceleration)
        {
            if (motion == null) throw new ArgumentNullException(nameof(motion));
            var current = new CourtPoint { x = motion.X, y = 0, z = motion.Z };
            return StepToward(motion, current, deltaTime, 0.0, acceleration);
        }

        private static void Initialize(LastShotDefenderMotion motion, CourtPoint position)
        {
            if (motion.Initialized) return;
            motion.X = position.x;
            motion.Z = position.z;
            motion.Initialized = true;
        }

        private static CourtPoint StepToward(LastShotDefenderMotion motion, CourtPoint target,
            double deltaTime, double maxSpeed, double acceleration)
        {
            double dt = Math.Max(0.0, deltaTime);
            if (dt <= 1e-6) return new CourtPoint { x = motion.X, y = 0, z = motion.Z };
            double dx = target.x - motion.X;
            double dz = target.z - motion.Z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            double desiredSpeed = distance > 1e-3
                ? Math.Min(Math.Max(0.0, maxSpeed), distance / ArriveSeconds) : 0.0;
            double desiredX = distance > 1e-3 ? dx / distance * desiredSpeed : 0.0;
            double desiredZ = distance > 1e-3 ? dz / distance * desiredSpeed : 0.0;
            double changeX = desiredX - motion.VelocityX;
            double changeZ = desiredZ - motion.VelocityZ;
            double change = Math.Sqrt(changeX * changeX + changeZ * changeZ);
            double maxChange = Math.Max(0.0, acceleration) * dt;
            if (change > maxChange)
            {
                changeX = changeX / change * maxChange;
                changeZ = changeZ / change * maxChange;
            }

            motion.VelocityX += changeX;
            motion.VelocityZ += changeZ;
            motion.X += motion.VelocityX * dt;
            motion.Z += motion.VelocityZ * dt;
            return new CourtPoint { x = motion.X, y = 0, z = motion.Z };
        }

        public static void Rebase(LastShotDefenderMotion motion, CourtPoint position)
        {
            if (motion == null) return;
            motion.X = position.x;
            motion.Z = position.z;
        }
    }

    /// <summary>Small time-stamped position history matching the web squad's player trail sampling.</summary>
    public sealed class LastShotPositionTrail
    {
        private const double RetentionSeconds = 1.2;
        private readonly List<(double Time, CourtPoint Position)> points = new();

        public void Clear() => points.Clear();

        public void Record(double time, CourtPoint position)
        {
            if (points.Count > 0 && time < points[points.Count - 1].Time - 1e-6)
                points.Clear();
            if (points.Count > 0 && Math.Abs(time - points[points.Count - 1].Time) < 1e-6)
                points[points.Count - 1] = (time, position);
            else
                points.Add((time, position));
            while (points.Count > 2 && time - points[0].Time > RetentionSeconds)
                points.RemoveAt(0);
        }

        public CourtPoint SampleAt(double time, CourtPoint fallback)
        {
            if (points.Count == 0) return fallback;
            if (time <= points[0].Time) return points[0].Position;
            for (int i = 0; i < points.Count - 1; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                if (time > b.Time) continue;
                double span = Math.Max(1e-4, b.Time - a.Time);
                double blend = Math.Max(0.0, Math.Min(1.0, (time - a.Time) / span));
                return new CourtPoint
                {
                    x = a.Position.x + (b.Position.x - a.Position.x) * blend,
                    y = 0,
                    z = a.Position.z + (b.Position.z - a.Position.z) * blend
                };
            }
            return points[points.Count - 1].Position;
        }

        public int Count => points.Count;
    }
}
