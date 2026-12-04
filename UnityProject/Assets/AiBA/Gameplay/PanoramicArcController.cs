using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    /// <summary>
    /// Exact code-level 1:1 port of frozen web v2.49.16 src/modes/panoramic.js:
    /// Gimbal-lock-free horizontal heading unwrapper & 3PT arc kinematics (R=7.95m, ±80°,
    /// 72°/s max angular speed, 1.2° deadzone, 1.0x/1.5x/2.0x gain, dirSign flip, recenter zero).
    /// Powers iOS CoreMotion gyro panoramic shooting & editor/desktop simulated angle testing.
    /// </summary>
    public sealed class PanoramicArcController
    {
        public const double ArcRadius = 7.95;
        public const double HoopZ = -8.00;
        public const double ReleaseY = 2.52;
        public const double MaxArcDeg = 80.0;
        public const double MaxArcRad = MaxArcDeg * Math.PI / 180.0;
        public const double MaxAngularSpeedRad = 72.0 * Math.PI / 180.0;
        public const double DeadzoneRad = 1.2 * Math.PI / 180.0;
        public const double MaxLateralX = 7.22;

        public static readonly double[] GainOptions = { 1.0, 1.5, 2.0 };

        private bool hasHeading;
        private double lastRawHeading;
        private double unwrappedHeading;
        private double zeroHeading;
        private int gainIndex = 1; // default 1.5x matching panoramic.js

        public double Gain => GainOptions[gainIndex];
        public int DirSign { get; private set; } = 1;
        public double TargetAngleRad { get; private set; }
        public double CurrentAngleRad { get; private set; }
        public double CurrentAngleDeg => CurrentAngleRad * 180.0 / Math.PI;
        public bool UsingSimulatedAngle { get; private set; }

        public void Reset()
        {
            hasHeading = false;
            lastRawHeading = 0.0;
            unwrappedHeading = 0.0;
            zeroHeading = 0.0;
            TargetAngleRad = 0.0;
            CurrentAngleRad = 0.0;
            UsingSimulatedAngle = false;
        }

        public void CycleGain()
        {
            gainIndex = (gainIndex + 1) % GainOptions.Length;
            if (hasHeading && !UsingSimulatedAngle)
                TargetAngleRad = HeadingToTargetAngle();
        }

        public void SetGain(double gain)
        {
            for (int i = 0; i < GainOptions.Length; i++)
            {
                if (Math.Abs(GainOptions[i] - gain) < 0.05)
                {
                    gainIndex = i;
                    break;
                }
            }
            if (hasHeading && !UsingSimulatedAngle)
                TargetAngleRad = HeadingToTargetAngle();
        }

        public void FlipDirection()
        {
            DirSign = -DirSign;
            if (hasHeading && !UsingSimulatedAngle)
                TargetAngleRad = HeadingToTargetAngle();
        }

        public void RecenterZero()
        {
            zeroHeading = unwrappedHeading;
            UsingSimulatedAngle = false;
            TargetAngleRad = 0.0;
        }

        public void SetSimulatedAngleDeg(double deg)
        {
            UsingSimulatedAngle = true;
            TargetAngleRad = Clamp(deg * Math.PI / 180.0, -MaxArcRad, MaxArcRad);
        }

        /// <summary>
        /// Feeds a raw compass/gyro horizontal heading (radians, clockwise-positive),
        /// unwrapping across ±π cleanly and mapping to [-80°, +80°] on the 3PT arc.
        /// </summary>
        public void FeedHeadingRadians(double rawHeadingRad)
        {
            UsingSimulatedAngle = false;
            if (!hasHeading)
            {
                hasHeading = true;
                lastRawHeading = rawHeadingRad;
                unwrappedHeading = rawHeadingRad;
                zeroHeading = rawHeadingRad;
            }
            else
            {
                double delta = WrapPi(rawHeadingRad - lastRawHeading);
                lastRawHeading = rawHeadingRad;
                unwrappedHeading += delta;
            }
            TargetAngleRad = HeadingToTargetAngle();
        }

        /// <summary>
        /// Gimbal-lock-free horizontal heading extraction from a 3D unit forward vector
        /// (e.g. phone back camera direction projected onto world XZ plane from iOS CoreMotion Input.gyro.attitude).
        /// </summary>
        public static double ExtractHorizontalHeading(double fx, double fy, double fz, double ux, double uz)
        {
            double lenSq = fx * fx + fz * fz;
            if (lenSq >= 0.04)
                return Math.Atan2(fx, fz);
            double upLenSq = ux * ux + uz * uz;
            if (upLenSq > 1e-5)
                return Math.Atan2(ux, uz);
            return 0.0;
        }

        public void Step(double dtSeconds)
        {
            if (dtSeconds <= 0.0) return;
            double diff = TargetAngleRad - CurrentAngleRad;
            if (Math.Abs(diff) <= DeadzoneRad) return;
            double maxStep = MaxAngularSpeedRad * dtSeconds;
            if (Math.Abs(diff) <= maxStep)
                CurrentAngleRad = TargetAngleRad;
            else
                CurrentAngleRad += Math.Sign(diff) * maxStep;
        }

        public CourtPoint CurrentOrigin()
        {
            double rawX = Math.Sin(CurrentAngleRad) * ArcRadius;
            double x = Clamp(rawX, -MaxLateralX, MaxLateralX);
            double z = HoopZ + Math.Cos(CurrentAngleRad) * ArcRadius;
            return new CourtPoint { x = x, y = ReleaseY, z = z };
        }

        public string ZoneLabel()
        {
            double deg = CurrentAngleDeg;
            if (deg <= -60.0) return "Left Corner";
            if (deg <= -22.0) return "Left Wing";
            if (deg < 22.0) return "Top of Key";
            if (deg < 60.0) return "Right Wing";
            return "Right Corner";
        }

        private double HeadingToTargetAngle()
        {
            return Clamp(-(unwrappedHeading - zeroHeading) * Gain * DirSign, -MaxArcRad, MaxArcRad);
        }

        public static double WrapPi(double a)
        {
            const double tau = Math.PI * 2.0;
            return ((a + Math.PI) % tau + tau) % tau - Math.PI;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
