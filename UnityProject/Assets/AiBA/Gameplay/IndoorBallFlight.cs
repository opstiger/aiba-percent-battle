using System;
using System.Collections.Generic;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum ShotOutcome { Swish, RattleIn, Bank, RimOut, Air }
    public enum BallEventKind { Rim, Board, Connector, Support, Scenery, Floor, Net, Made, Decided }

    public sealed class BallFlightEvent
    {
        public BallEventKind Kind { get; }
        public double Seconds { get; }
        public CourtPoint Position { get; }
        public double Impulse { get; internal set; }

        internal BallFlightEvent(BallEventKind kind, double seconds, CourtPoint position, double impulse)
        {
            Kind = kind;
            Seconds = seconds;
            Position = position;
            Impulse = impulse;
        }
    }

    public readonly struct BallFlightSample
    {
        public readonly CourtPoint Position;
        public readonly CourtPoint Spin;

        internal BallFlightSample(CourtPoint position, CourtPoint spin)
        {
            Position = position;
            Spin = spin;
        }
    }

    public sealed class BallFlight
    {
        private readonly List<BallFlightSample> samples;

        public ShotOutcome Outcome { get; }
        public bool Made => Outcome == ShotOutcome.Swish || Outcome == ShotOutcome.RattleIn || Outcome == ShotOutcome.Bank;
        public double Duration { get; }
        public IReadOnlyList<BallFlightEvent> Events { get; }

        internal BallFlight(ShotOutcome outcome, double duration, List<BallFlightSample> samples, List<BallFlightEvent> events)
        {
            Outcome = outcome;
            Duration = duration;
            this.samples = samples;
            Events = events.AsReadOnly();
        }

        public BallFlightSample SampleAt(double seconds)
        {
            if (double.IsNaN(seconds)) throw new ArgumentException("A sample time is required.", nameof(seconds));

            // Use the web sampler's regular sample grid, including its terminal point.
            var frame = Math.Clamp(seconds / IndoorBallFlight.SampleSeconds, 0, samples.Count - 1);
            var index = Math.Min(samples.Count - 2, (int)frame);
            var amount = frame - index;
            var from = samples[index];
            var to = samples[index + 1];
            return new BallFlightSample(Lerp(from.Position, to.Position, amount), Lerp(from.Spin, to.Spin, amount));
        }

        private static CourtPoint Lerp(CourtPoint from, CourtPoint to, double amount) => new CourtPoint
        {
            x = from.x + (to.x - from.x) * amount,
            y = from.y + (to.y - from.y) * amount,
            z = from.z + (to.z - from.z) * amount
        };
    }

    /// <summary>Indoor soft-rim ball flight from the frozen web physics model, in meters and seconds.</summary>
    public static class IndoorBallFlight
    {
        internal const double Gravity = 9.8;
        internal const double StepSeconds = 1.0 / 480;
        private const int SampleEvery = 4;
        internal const double SampleSeconds = StepSeconds * SampleEvery;
        internal const double BallRadius = .16;
        internal const double RimRadius = .30;
        internal const double RimTube = .035;
        internal const double RimHeight = 3.05;
        internal const double RimZ = -8;

        private static readonly Vector Up = new Vector(0, 1, 0);
        private static readonly Box[] Boxes =
        {
            new Box(BallEventKind.Board, new Vector(-.995, 2.905, -8.68), new Vector(.995, 4.095, -8.56), .58, .25),
            new Box(BallEventKind.Connector, new Vector(-.06, 3.015, -8.58), new Vector(.06, 3.085, -8.30), .45, .3),
            new Box(BallEventKind.Support, new Vector(-.12, 3.33, -11.22), new Vector(.12, 3.57, -8.68), .45, .3),
            new Box(BallEventKind.Support, new Vector(-.19, 0, -11.41), new Vector(.19, 3.4, -11.03), .45, .3),
            new Box(BallEventKind.Support, new Vector(-.38, 0, -11.60), new Vector(.38, 1.86, -10.84), .45, .3),
            new Box(BallEventKind.Scenery, new Vector(-7.5, 0, -13.21), new Vector(7.5, 1.1, -13.05), .35, .3)
        };

        public static BallFlight Simulate(CourtPoint origin, CourtPoint velocity, CourtPoint spin)
            => Simulate(origin, velocity, spin, false);

        internal static bool CalibrationMade(CourtPoint origin, CourtPoint velocity, CourtPoint spin)
            => Simulate(origin, velocity, spin, true).Made;

        private static BallFlight Simulate(CourtPoint origin, CourtPoint velocity, CourtPoint spin, bool calibration)
        {
            var ball = new State { Position = new Vector(origin), Velocity = new Vector(velocity), Spin = new Vector(spin) };
            var samples = new List<BallFlightSample> { Sample(ball) };
            var events = new List<BallFlightEvent>();
            var lastEvents = new Dictionary<BallEventKind, (double time, BallFlightEvent entry)>();
            var above = origin.y;
            var time = 0.0;
            var step = 0;
            var still = 0.0;
            var rimRest = 0.0;
            var wedge = 0.0;
            var entered = false;
            var made = false;
            var netDone = false;
            double? decided = null;
            var rimHits = 0;
            var boardHits = 0;
            var outcome = ShotOutcome.Air;

            bool Record(BallEventKind kind, double impulse)
            {
                if (lastEvents.TryGetValue(kind, out var last) && time - last.time < .05)
                {
                    last.entry.Impulse = Math.Max(last.entry.Impulse, impulse);
                    lastEvents[kind] = (time, last.entry);
                    return false;
                }

                var entry = new BallFlightEvent(kind, time, ball.Position.Point, impulse);
                events.Add(entry);
                lastEvents[kind] = (time, entry);
                return true;
            }

            while (time < (calibration ? 4 : 6))
            {
                time = ++step * StepSeconds;
                ball.Position += ball.Velocity * StepSeconds - Up * (.5 * Gravity * StepSeconds * StepSeconds);
                ball.Velocity -= Up * (Gravity * StepSeconds);

                var impulse = ContactRim(ref ball);
                if (impulse > 0 && Record(BallEventKind.Rim, impulse))
                    rimHits++;

                foreach (var box in Boxes)
                {
                    if (calibration && box.Kind == BallEventKind.Scenery) continue;
                    impulse = ContactBox(ref ball, box);
                    if (impulse > 0 && Record(box.Kind, impulse) && box.Kind == BallEventKind.Board)
                        boardHits++;
                }

                if (ball.Position.Y < BallRadius)
                {
                    impulse = Resolve(ref ball, Up, BallRadius - ball.Position.Y, .78, .45);
                    if (impulse > .4) Record(BallEventKind.Floor, impulse);
                }

                if (ball.Position.Y <= BallRadius + .002 && Math.Abs(ball.Velocity.Y) < .3)
                {
                    var drag = Math.Exp(-1.2 * StepSeconds);
                    ball.Velocity = new Vector(ball.Velocity.X * drag, ball.Velocity.Y, ball.Velocity.Z * drag);
                    ball.Spin *= drag;
                }

                var radius = HorizontalDistance(ball.Position.X, ball.Position.Z - RimZ);
                if (!made)
                {
                    if (above >= RimHeight && ball.Position.Y < RimHeight && radius < RimRadius - RimTube)
                        entered = true;
                    else if (entered && ball.Position.Y >= RimHeight)
                        entered = false;
                }

                var netPush = ApplyNet(ref ball, entered, made, ref netDone);
                if (netPush > .05) Record(BallEventKind.Net, netPush);
                if (!made && entered && ball.Position.Y < RimHeight - .42)
                {
                    made = true;
                    outcome = boardHits > 0 ? ShotOutcome.Bank : rimHits > 0 ? ShotOutcome.RattleIn : ShotOutcome.Swish;
                    Record(BallEventKind.Made, Math.Abs(ball.Velocity.Y));
                    if (!decided.HasValue)
                    {
                        decided = time;
                        Record(BallEventKind.Decided, 0);
                    }
                }
                if (!decided.HasValue && !entered && ball.Position.Y < RimHeight - .45 && above >= RimHeight - .45)
                {
                    decided = time;
                    Record(BallEventKind.Decided, 0);
                }

                var speed = ball.Velocity.Length;
                var onRim = lastEvents.TryGetValue(BallEventKind.Rim, out var rim) && time - rim.time < .02;
                rimRest = onRim && speed < .25 ? rimRest + StepSeconds : 0;
                if (rimRest > .25)
                {
                    var divisor = radius == 0 ? 1 : radius;
                    var direction = radius < RimRadius ? -1 : 1;
                    ball.Velocity += new Vector(ball.Position.X / divisor * direction * .35, 0,
                        (ball.Position.Z - RimZ) / divisor * direction * .35);
                    rimRest = 0;
                }

                wedge = !made && ball.Position.Y > RimHeight - .2 && speed < .15 ? wedge + StepSeconds : 0;
                if (wedge > .4)
                {
                    ball.Velocity += new Vector(ball.Position.X >= 0 ? .9 : -.9, 0, .25);
                    wedge = 0;
                }

                if (step % SampleEvery == 0) samples.Add(Sample(ball));
                above = ball.Position.Y;
                if (decided.HasValue && (calibration || time > decided.Value + 2.4)) break;
                still = ball.Position.Y <= BallRadius + .002 && speed < .05 ? still + StepSeconds : 0;
                if (still > .2) break;
            }

            if (step % SampleEvery != 0) samples.Add(Sample(ball));
            if (!decided.HasValue) Record(BallEventKind.Decided, 0);
            if (!made && (rimHits > 0 || boardHits > 0)) outcome = ShotOutcome.RimOut;
            return new BallFlight(outcome, time, samples, events);
        }

        private static BallFlightSample Sample(State state) => new BallFlightSample(state.Position.SinglePrecision, state.Spin.SinglePrecision);

        private static double Resolve(ref State ball, Vector normal, double penetration, double restitution, double friction)
        {
            ball.Position += normal * penetration;
            var contactVelocity = ball.Velocity + Vector.Cross(ball.Spin, normal) * -BallRadius;
            var normalSpeed = Vector.Dot(contactVelocity, normal);
            if (normalSpeed >= 0) return 0;

            var impulse = -(1 + (normalSpeed > -.25 ? 0 : restitution)) * normalSpeed;
            var tangent = contactVelocity - normal * normalSpeed;
            var slip = tangent.Length;
            if (slip > 1e-7 && friction > 0)
            {
                var magnitude = Math.Min(friction * impulse, slip / 2.5);
                var direction = tangent / slip;
                ball.Velocity -= direction * magnitude;
                ball.Spin += Vector.Cross(normal, direction) * (1.5 * magnitude / BallRadius);
            }
            ball.Velocity += normal * impulse;
            return impulse;
        }

        private static double ContactRim(ref State ball)
        {
            var x = ball.Position.X;
            var z = ball.Position.Z - RimZ;
            var radius = HorizontalDistance(x, z);
            if (radius < RimRadius - BallRadius - RimTube - .01) return 0;

            var nearest = radius > 1e-6
                ? new Vector(x / radius * RimRadius, RimHeight, RimZ + z / radius * RimRadius)
                : new Vector(RimRadius, RimHeight, RimZ);
            var delta = ball.Position - nearest;
            var distance = delta.Length;
            var reach = BallRadius + RimTube;
            if (distance >= reach || distance < 1e-7) return 0;

            var normal = delta / distance;
            var normalSpeed = -Vector.Dot(ball.Velocity, normal);
            var outward = Math.Clamp((radius - (RimRadius + .028)) / .065, 0, 1) * (normal.Z > -.35 ? 1 : .35);
            var hard = Math.Clamp((normalSpeed - 3) / 2.5, 0, 1) * outward;
            return Resolve(ref ball, normal, reach - distance, .32 + (.68 - .32) * hard, .40 * (1 - .42 * hard));
        }

        private static double ContactBox(ref State ball, Box box)
        {
            var p = ball.Position;
            var nearest = new Vector(Math.Clamp(p.X, box.Min.X, box.Max.X),
                Math.Clamp(p.Y, box.Min.Y, box.Max.Y), Math.Clamp(p.Z, box.Min.Z, box.Max.Z));
            var delta = p - nearest;
            var distance = delta.Length;
            if (distance >= BallRadius) return 0;
            if (distance >= 1e-7)
                return Resolve(ref ball, delta / distance, BallRadius - distance, box.Restitution, box.Friction);

            var normal = new Vector(-1, 0, 0);
            var depth = p.X - box.Min.X;
            NearestFace(box.Max.X - p.X, new Vector(1, 0, 0), ref depth, ref normal);
            NearestFace(p.Y - box.Min.Y, new Vector(0, -1, 0), ref depth, ref normal);
            NearestFace(box.Max.Y - p.Y, Up, ref depth, ref normal);
            NearestFace(p.Z - box.Min.Z, new Vector(0, 0, -1), ref depth, ref normal);
            NearestFace(box.Max.Z - p.Z, new Vector(0, 0, 1), ref depth, ref normal);
            return Resolve(ref ball, normal, depth + BallRadius, box.Restitution, box.Friction);
        }

        private static void NearestFace(double distance, Vector face, ref double current, ref Vector normal)
        {
            if (distance >= current) return;
            current = distance;
            normal = face;
        }

        private static double ApplyNet(ref State ball, bool entered, bool made, ref bool netDone)
        {
            if (!entered || netDone || ball.Position.Y >= RimHeight) return 0;
            if (ball.Position.Y < RimHeight - .45 - .08)
            {
                if (made) netDone = true;
                return 0;
            }

            var depth = Math.Clamp((RimHeight - ball.Position.Y) / .45, 0, 1);
            var allowed = Math.Max(.02, RimRadius - (RimRadius - .20) * depth - BallRadius * .55);
            var x = ball.Position.X;
            var z = ball.Position.Z - RimZ;
            var radius = HorizontalDistance(x, z);
            var push = 0.0;
            if (radius > allowed)
            {
                var direction = new Vector(x / radius, 0, z / radius);
                ball.Position = new Vector(direction.X * allowed, ball.Position.Y, RimZ + direction.Z * allowed);
                push = Math.Max(0, Vector.Dot(ball.Velocity, direction));
                if (push > 0) ball.Velocity -= direction * (1.25 * push);
            }
            var drag = Math.Exp(-3 * StepSeconds);
            ball.Velocity = new Vector(ball.Velocity.X * drag, ball.Velocity.Y * Math.Exp(-1.6 * StepSeconds), ball.Velocity.Z * drag);
            ball.Spin *= Math.Exp(-4 * StepSeconds);
            return push;
        }

        private static double HorizontalDistance(double x, double z) => Math.Sqrt(x * x + z * z);

        private struct State
        {
            public Vector Position;
            public Vector Velocity;
            public Vector Spin;
        }

        private readonly struct Box
        {
            public readonly BallEventKind Kind;
            public readonly Vector Min;
            public readonly Vector Max;
            public readonly double Restitution;
            public readonly double Friction;
            public Box(BallEventKind kind, Vector min, Vector max, double restitution, double friction)
            {
                Kind = kind;
                Min = min;
                Max = max;
                Restitution = restitution;
                Friction = friction;
            }
        }

        // Keep integration in double precision and store samples at web Float32 precision.
        private readonly struct Vector
        {
            public readonly double X;
            public readonly double Y;
            public readonly double Z;
            public Vector(double x, double y, double z) { X = x; Y = y; Z = z; }
            public Vector(CourtPoint point) : this(point.x, point.y, point.z) { }
            public double Length => Math.Sqrt(Dot(this, this));
            public CourtPoint Point => new CourtPoint { x = X, y = Y, z = Z };
            public CourtPoint SinglePrecision => new CourtPoint { x = (float)X, y = (float)Y, z = (float)Z };
            public static Vector operator +(Vector a, Vector b) => new Vector(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static Vector operator -(Vector a, Vector b) => new Vector(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static Vector operator *(Vector a, double scale) => new Vector(a.X * scale, a.Y * scale, a.Z * scale);
            public static Vector operator /(Vector a, double divisor) => new Vector(a.X / divisor, a.Y / divisor, a.Z / divisor);
            public static double Dot(Vector a, Vector b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static Vector Cross(Vector a, Vector b) => new Vector(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }
    }
}
