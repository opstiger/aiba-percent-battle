using System;
using System.IO;
using AiBA.Contracts;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class IndoorBallFlightCheck
    {
        private const double PositionTolerance = .005;
        private const double TimeTolerance = 1.0 / 60;

        [Serializable] private sealed class ReferenceFile
        {
            public Cases trajectory = new Cases();
            public Reference[] launchCalibration = Array.Empty<Reference>();
        }
        [Serializable] private sealed class Cases
        {
            public Reference swish = new Reference();
            public Reference bank = new Reference();
            public Reference rattleIn = new Reference();
            public Reference rimOut = new Reference();
            public Reference air = new Reference();
        }

        [Serializable] private sealed class Reference
        {
            public LaunchInput input = new LaunchInput();
            public double[] initialVelocity = Array.Empty<double>();
            public double[] initialSpin = Array.Empty<double>();
            public bool made = false;
            public Mark[] events = Array.Empty<Mark>();
            public Point[] points = Array.Empty<Point>();
        }

        [Serializable] private sealed class LaunchInput
        {
            public double[] start = Array.Empty<double>();
            public double tf = 0;
            public double u = 0;
            public double lat = 0;
            public double noise = 0;
            public double luck = -1;
            public double power = 0;
            public double ideal = 0;
            public string difficulty = "";
        }
        [Serializable] private sealed class Mark { public string type = ""; public double seconds = 0; }
        [Serializable] private sealed class Point { public double seconds = 0; public double[] position = Array.Empty<double>(); }

        public static void Run()
        {
            var file = Path.Combine(Application.dataPath, "..", "TestData", "rack-rush-web-reference-v2.49.16.json");
            var fixture = JsonUtility.FromJson<ReferenceFile>(File.ReadAllText(file));
            var launcher = new IndoorShotLauncher();
            Check(launcher, fixture.trajectory.swish, ShotOutcome.Swish);
            Check(launcher, fixture.trajectory.bank, ShotOutcome.Bank);
            Check(launcher, fixture.trajectory.rattleIn, ShotOutcome.RattleIn);
            Check(launcher, fixture.trajectory.rimOut, ShotOutcome.RimOut);
            Check(launcher, fixture.trajectory.air, ShotOutcome.Air);
            Require(fixture.launchCalibration.Length == 9, "three launch points per difficulty");
            var maxLaunchError = 0.0;
            foreach (var reference in fixture.launchCalibration)
            {
                var launch = CheckLaunch(launcher, reference);
                maxLaunchError = Math.Max(maxLaunchError, Difference(launch.Velocity, reference.initialVelocity));
            }
            Debug.Log($"[AiBA][CORE-01] Three difficulties: max launch velocity error {maxLaunchError:F8} m/s");
            Debug.Log("[AiBA][CORE-01] PASS all five frozen indoor flight cases");
        }

        private static CourtPoint ToPoint(double[] values) => new CourtPoint { x = values[0], y = values[1], z = values[2] };

        private static BallLaunch CheckLaunch(IndoorShotLauncher launcher, Reference reference)
        {
            const double launchTolerance = .000001;
            var input = reference.input;
            var difficulty = string.IsNullOrEmpty(input.difficulty) ? ShotDifficulty.Normal
                : Enum.Parse<ShotDifficulty>(input.difficulty, true);
            var meter = input.ideal > 0 ? new ShotMeter(input.power, input.ideal) : (ShotMeter?)null;
            double? luck = input.luck >= 0 ? input.luck : null;
            var launch = launcher.Launch(ToPoint(input.start), input.tf, input.u, input.lat, input.noise, luck, difficulty, meter);
            Require(Difference(launch.Velocity, reference.initialVelocity) <= launchTolerance,
                $"{difficulty}: launch velocity differs by {Difference(launch.Velocity, reference.initialVelocity):R}");
            Require(Difference(launch.Spin, reference.initialSpin) <= launchTolerance, $"{difficulty}: launch spin");
            return launch;
        }

        private static void Check(IndoorShotLauncher launcher, Reference reference, ShotOutcome expected)
        {
            var launch = CheckLaunch(launcher, reference);
            var flight = IndoorBallFlight.Simulate(ToPoint(reference.input.start), launch.Velocity, launch.Spin);
            Require(flight.Outcome == expected && flight.Made == reference.made, $"{expected}: outcome {flight.Outcome}");
            Require(flight.Events.Count == reference.events.Length, $"{expected}: event count {flight.Events.Count}");
            var maxTimeError = 0.0;
            for (var i = 0; i < reference.events.Length; i++)
            {
                var mark = reference.events[i];
                var actual = flight.Events[i];
                Require(string.Equals(actual.Kind.ToString(), mark.type, StringComparison.OrdinalIgnoreCase),
                    $"{expected}: event {i} expected {mark.type}, got {actual.Kind}");
                var error = Math.Abs(actual.Seconds - mark.seconds);
                maxTimeError = Math.Max(error, maxTimeError);
                Require(error <= TimeTolerance, $"{expected}: event {i} timing error {error:R}");
            }

            var maxPositionError = 0.0;
            foreach (var point in reference.points)
            {
                var actual = flight.SampleAt(point.seconds).Position;
                var error = Difference(actual, point.position);
                maxPositionError = Math.Max(error, maxPositionError);
                Require(error <= PositionTolerance, $"{expected}: position at {point.seconds}s differs by {error:R} m");
            }
            Debug.Log($"[AiBA][CORE-01] {expected}: max position {maxPositionError:F8} m, max time {maxTimeError:F8} s");
        }

        private static double Difference(CourtPoint actual, double[] expected)
        {
            var dx = actual.x - expected[0];
            var dy = actual.y - expected[1];
            var dz = actual.z - expected[2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static void Require(bool passed, string label)
        {
            if (!passed) throw new InvalidOperationException("[AiBA][CORE-01] " + label);
        }
    }
}
