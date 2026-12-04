using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum GameModeKind
    {
        RackRushClassic = 0,
        RackRushSpeed100 = 1,
        ThreePointContest = 2,
        FreePractice = 3
    }

    public readonly struct ThreePointSpot
    {
        public readonly int Index;
        public readonly string Label;
        public readonly CourtPoint Origin;

        public ThreePointSpot(int index, string label, double x, double y, double z)
        {
            Index = index;
            Label = label;
            Origin = new CourtPoint { x = x, y = y, z = z };
        }
    }

    /// <summary>
    /// Five standard 3-point arc shooting spots locked 1:1 to frozen web v2.49.16
    /// src/data/game-config.js RACKS around HOOP (0, 3.05, -8.0).
    /// </summary>
    public static class ThreePointSpots
    {
        private const double HoopZ = -8.00;

        public static readonly ThreePointSpot[] All =
        {
            new ThreePointSpot(0, "Left Corner", -7.20, 2.52, -6.15),
            new ThreePointSpot(1, "Left Wing", -5.62, 2.52, -2.38),
            new ThreePointSpot(2, "Top of Key", 0.00, 2.52, -0.05),
            new ThreePointSpot(3, "Right Wing", 5.62, 2.52, -2.38),
            new ThreePointSpot(4, "Right Corner", 7.20, 2.52, -6.15)
        };

        public static ThreePointSpot Get(int index)
        {
            int clamped = ((index % All.Length) + All.Length) % All.Length;
            return All[clamped];
        }

        public static string LabelFor(int index) => Get(index).Label;

        public static double FlightSecondsFor(CourtPoint origin)
        {
            double dx = origin.x;
            double dz = origin.z - HoopZ;
            double dist = Math.Sqrt(dx * dx + dz * dz);
            return (0.78 + dist * 0.062) * 1.10;
        }
    }
}
