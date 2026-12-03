using System;
using System.Collections.Generic;
using AiBA.Contracts;
using static AiBA.Gameplay.IndoorBallFlight;

namespace AiBA.Gameplay
{
    public enum ShotDifficulty { Normal, Easy, Hard }

    public readonly struct ShotMeter
    {
        public readonly double Power;
        public readonly double Ideal;

        public ShotMeter(double power, double ideal)
        {
            Power = power;
            Ideal = ideal;
        }
    }

    public readonly struct BallLaunch
    {
        public readonly CourtPoint Velocity;
        public readonly CourtPoint Spin;

        internal BallLaunch(CourtPoint velocity, CourtPoint spin)
        {
            Velocity = velocity;
            Spin = spin;
        }
    }

    /// <summary>Maps the indoor Rack Rush release and its supplied random samples to launch velocity.</summary>
    public sealed class IndoorShotLauncher
    {
        private const double Assist = .12;
        private const double LongScale = .38;
        private const double Jitter = .05;
        private const double LuckChance = .25;
        private const int SamplesPerBand = 24;
        private static readonly (double Error, double Noise, double Luck)[] Samples = CreateSamples();

        private readonly Dictionary<(double, double, double, double), Calibration> calibrations = new();
        private readonly Dictionary<(double, double, double, double, ShotDifficulty), double> equalizations = new();

        public BallLaunch Launch(CourtPoint origin, double secondsToHoop, double error, double lateralError,
            double noise, double? luck, ShotDifficulty difficulty = ShotDifficulty.Normal, ShotMeter? meter = null)
        {
            if (!(secondsToHoop > 0) || double.IsInfinity(secondsToHoop))
                throw new ArgumentOutOfRangeException(nameof(secondsToHoop));

            var aim = Aim(origin, secondsToHoop);
            var calibration = GetCalibration(origin, secondsToHoop, aim);
            var balance = GetBalance(origin, secondsToHoop, aim, calibration, difficulty);
            var depth = Depth(origin, calibration, error, noise, luck, balance, difficulty);
            if (meter is ShotMeter reading && double.IsFinite(reading.Power) && reading.Ideal > 0 && error > 1)
            {
                var over = Math.Clamp((reading.Power - reading.Ideal) / Math.Max(1, 100 - reading.Ideal), 0, 1);
                depth += 1.25 * over * over * Math.Clamp(error - 1, 0, 1);
            }

            var velocity = Velocity(origin, aim, calibration, depth, lateralError);
            if (meter is ShotMeter low && double.IsFinite(low.Power) && low.Ideal > 0 && low.Power < low.Ideal * .65)
            {
                var fraction = Math.Clamp(low.Power / (low.Ideal * .65), 0, 1);
                var factor = .15 + .85 * fraction * fraction * (3 - 2 * fraction);
                velocity = Point(velocity.x * factor, velocity.y * factor, velocity.z * factor);
            }
            return new BallLaunch(velocity, Backspin(velocity));
        }

        private Calibration GetCalibration(CourtPoint origin, double seconds, CourtPoint aim)
        {
            var key = (Math.Round(origin.x, 3), Math.Round(origin.y, 3), Math.Round(origin.z, 3), Math.Round(seconds, 4));
            if (calibrations.TryGetValue(key, out var cached)) return cached;

            var low = ScaleForDepth(origin, aim, -.2);
            var high = ScaleForDepth(origin, aim, .2);
            for (var i = 0; i < 40; i++)
            {
                var left = high - (high - low) * .618;
                var right = low + (high - low) * .618;
                if (Clearance(origin, aim, left) < Clearance(origin, aim, right)) low = left;
                else high = right;
            }
            var scale = (low + high) / 2;
            var calibration = new Calibration(scale, CrossOffset(origin, aim, scale));
            if (calibrations.Count > 256) calibrations.Clear();
            calibrations.Add(key, calibration);
            return calibration;
        }

        private double GetBalance(CourtPoint origin, double seconds, CourtPoint aim, Calibration calibration, ShotDifficulty difficulty)
        {
            var key = (Math.Round(origin.x, 1), Math.Round(origin.y, 1), Math.Round(origin.z, 1), Math.Round(seconds, 2), difficulty);
            if (equalizations.TryGetValue(key, out var cached)) return cached;

            var underSave = difficulty == ShotDifficulty.Easy ? .16 : difficulty == ShotDifficulty.Hard ? 0 : .10;
            var target = 0.0;
            foreach (var sample in Samples)
            {
                var error = Math.Abs(sample.Error);
                if (error <= .5) target++;
                else if (error <= 1.8) target += (error <= 1 ? .5 : .15) + (sample.Error > 0 ? .15 : underSave);
            }
            target /= Samples.Length;

            var low = .15;
            var high = 3.0;
            for (var i = 0; i < 6; i++)
            {
                var balance = (low + high) / 2;
                var makes = 0;
                foreach (var sample in Samples)
                {
                    var depth = Depth(origin, calibration, sample.Error, sample.Noise, sample.Luck, balance, difficulty);
                    var velocity = Velocity(origin, aim, calibration, depth, 0);
                    if (CalibrationMade(origin, velocity, Backspin(velocity))) makes++;
                }
                if ((double)makes / Samples.Length > target) low = balance;
                else high = balance;
            }

            var result = (low + high) / 2;
            if (equalizations.Count > 128) equalizations.Clear();
            equalizations.Add(key, result);
            return result;
        }

        private static double Depth(CourtPoint origin, Calibration calibration, double error, double noise,
            double? luck, double balance, ShotDifficulty difficulty)
        {
            var magnitude = Math.Abs(error);
            if (magnitude > 1 && luck is double roll)
            {
                var taper = magnitude <= 1.8 ? 1 : Math.Max(0, 1 - (magnitude - 1.8) / .4);
                if (taper > 0 && roll < LuckChance * taper) magnitude = .8 + .25 * (roll / (LuckChance * taper));
            }

            var shaped = magnitude <= .5 ? magnitude * Assist : .5 * Assist + (magnitude - .5);
            var jitterWeight = magnitude <= .5 ? Assist : Assist + (1 - Assist) * Math.Min(1, (magnitude - .5) * 2);
            var forward = RimZ - origin.z;
            var facing = Math.Abs(forward) / HorizontalDistanceOrOne(origin.x, forward);
            var straight = Math.Pow(Math.Clamp((facing - .9) / .1, 0, 1), 2);
            var shortScale = difficulty == ShotDifficulty.Hard ? .22 : .18;
            var slope = error < 0 ? -shortScale : LongScale;
            var depth = calibration.Depth + slope * shaped * (magnitude > .5 ? balance : 1) + noise * Jitter * jitterWeight;
            return Math.Min(depth, calibration.Depth + 1.9 + (.72 - 1.9) * straight);
        }

        private static CourtPoint Aim(CourtPoint origin, double seconds)
            => Point(-origin.x / seconds, (RimHeight - origin.y) / seconds + .5 * Gravity * seconds, (RimZ - origin.z) / seconds);

        private static double CrossOffset(CourtPoint origin, CourtPoint aim, double scale)
        {
            var vy = aim.y * scale;
            var discriminant = vy * vy + 2 * Gravity * (origin.y - RimHeight);
            if (discriminant < 0) return double.NegativeInfinity;

            var time = (vy + Math.Sqrt(discriminant)) / Gravity;
            var dz = RimZ - origin.z;
            var distance = HorizontalDistanceOrOne(origin.x, dz);
            return (-aim.x * scale * time * origin.x + aim.z * scale * time * dz) / distance - distance;
        }

        private static double ScaleForDepth(CourtPoint origin, CourtPoint aim, double depth)
        {
            var low = .7;
            var high = 1.35;
            for (var i = 0; i < 48; i++)
            {
                var scale = (low + high) / 2;
                if (CrossOffset(origin, aim, scale) < depth) low = scale;
                else high = scale;
            }
            return (low + high) / 2;
        }

        private static double Clearance(CourtPoint origin, CourtPoint aim, double scale)
        {
            var vx = aim.x * scale;
            var vy = aim.y * scale;
            var vz = aim.z * scale;
            var best = double.PositiveInfinity;
            double? crossing = null;
            var previousY = origin.y;
            for (var t = 0.0; t < 3; t += StepSeconds)
            {
                var x = origin.x + vx * t;
                var y = origin.y + vy * t - .5 * Gravity * t * t;
                var z = origin.z + vz * t;
                var dz = z - RimZ;
                var radius = Math.Sqrt(x * x + dz * dz);
                if (!crossing.HasValue && previousY >= RimHeight && y < RimHeight) crossing = radius;
                previousY = y;
                if (y < RimHeight - .5 && vy - Gravity * t < 0) break;
                if (radius > RimRadius + .5) continue;

                var distanceX = x - (radius > 1e-6 ? x / radius : 1) * RimRadius;
                var distanceY = y - RimHeight;
                var distanceZ = z - (RimZ + (radius > 1e-6 ? dz / radius : 0) * RimRadius);
                var gap = Math.Sqrt(distanceX * distanceX + distanceY * distanceY + distanceZ * distanceZ) - (BallRadius + RimTube);
                best = Math.Min(gap, best);
            }

            if (!crossing.HasValue) return -10;
            var inside = RimRadius - RimTube - crossing.Value;
            return inside < 0 ? inside - 1 : best;
        }

        private static CourtPoint Velocity(CourtPoint origin, CourtPoint aim, Calibration calibration, double depth, double lateral)
        {
            var scale = depth == calibration.Depth ? calibration.Scale : ScaleForDepth(origin, aim, depth);
            var angle = lateral * .9 / HorizontalDistanceOrOne(origin.x, RimZ - origin.z);
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            return Point((aim.x * cos - aim.z * sin) * scale, aim.y * scale, (aim.x * sin + aim.z * cos) * scale);
        }

        private static CourtPoint Backspin(CourtPoint velocity)
        {
            var horizontal = HorizontalDistanceOrOne(velocity.x, velocity.z);
            return Point(-velocity.z / horizontal * 12, 0, velocity.x / horizontal * 12);
        }

        private static double HorizontalDistanceOrOne(double x, double z)
        {
            var distance = Math.Sqrt(x * x + z * z);
            return distance == 0 ? 1 : distance;
        }

        private static CourtPoint Point(double x, double y, double z) => new CourtPoint { x = x, y = y, z = z };

        private readonly struct Calibration
        {
            public readonly double Scale;
            public readonly double Depth;
            public Calibration(double scale, double depth) { Scale = scale; Depth = depth; }
        }

        private static (double, double, double)[] CreateSamples()
        {
            var samples = new (double, double, double)[SamplesPerBand * 2];
            var index = 0;
            foreach (var sigma in new[] { .7, 1.5 })
            {
                for (var i = 0; i < SamplesPerBand; i++)
                {
                    var noise = ((i + .5) * .6180339887 + (sigma > 1 ? .5 : 0)) % 1;
                    var luck = ((i + .5) * .7548776662 + (sigma > 1 ? .25 : 0)) % 1;
                    samples[index++] = (NormalQuantile((i + .5) / SamplesPerBand) * sigma,
                        NormalQuantile(Math.Clamp(noise, .001, .999)), luck);
                }
            }
            return samples;
        }

        // Acklam quantile approximation, using the same coefficients as the web calibration.
        private static double NormalQuantile(double probability)
        {
            if (probability < .02425 || probability > 1 - .02425)
            {
                var lower = probability < .02425;
                var q = Math.Sqrt(-2 * Math.Log(lower ? probability : 1 - probability));
                var numerator = (((((-.00778489400243029 * q - .322396458041136) * q - 2.40075827716184) * q
                    - 2.54973253934373) * q + 4.37466414146497) * q + 2.93816398269878);
                var denominator = ((((.00778469570904146 * q + .32246712907004) * q + 2.445134137143) * q
                    + 3.75440866190742) * q + 1);
                return (lower ? 1 : -1) * numerator / denominator;
            }
            var centered = probability - .5;
            var square = centered * centered;
            var top = (((((-39.6968302866538 * square + 220.946098424521) * square - 275.928510446969) * square
                + 138.357751867269) * square - 30.6647980661472) * square + 2.50662827745924);
            var bottom = (((((-54.4760987982241 * square + 161.585836858041) * square - 155.698979859887) * square
                + 66.8013118877197) * square - 13.2806815528857) * square + 1);
            return top * centered / bottom;
        }
    }
}
