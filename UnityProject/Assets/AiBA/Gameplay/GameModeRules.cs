using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    public enum GameModeKind
    {
        RackRushClassic = 0,
        RackRushSpeed100 = 1,
        ThreePointContest = 2,
        FreePractice = 3,
        PercentBattle = 4,
        Panoramic = 5,
        LastShot = 6
    }

    public readonly struct BattleSpotSpec
    {
        public readonly int Index;
        public readonly string Label;
        public readonly int Points;
        public readonly bool IsDeep;
        public readonly bool IsSuper;
        public readonly double IdealPower;
        public readonly CourtPoint Origin;

        public BattleSpotSpec(int index, string label, int points, bool isDeep, bool isSuper, double idealPower, double x, double y, double z)
        {
            Index = index;
            Label = label;
            Points = points;
            IsDeep = isDeep;
            IsSuper = isSuper;
            IdealPower = idealPower;
            Origin = new CourtPoint { x = x, y = y, z = z };
        }
    }

    /// <summary>
    /// Exact 8 Percent Battle spots locked 1:1 to frozen web v2.49.16 src/data/game-config.js BATTLE_SPOTS:
    /// 5x 3PT spots (stock 5, 10s reload), 2x 5PT deep spots (stock 1, 10s reload), 1x 10PT halfcourt super spot.
    /// </summary>
    public static class PercentBattleSpots
    {
        public static readonly BattleSpotSpec[] All =
        {
            new BattleSpotSpec(0, "Left Corner", 3, false, false, 74, -7.20, 2.52, -6.15),
            new BattleSpotSpec(1, "Left Wing", 3, false, false, 74, -5.62, 2.52, -2.38),
            new BattleSpotSpec(2, "Top of Key", 3, false, false, 74, 0.00, 2.52, -0.05),
            new BattleSpotSpec(3, "Right Wing", 3, false, false, 74, 5.62, 2.52, -2.38),
            new BattleSpotSpec(4, "Right Corner", 3, false, false, 74, 7.20, 2.52, -6.15),
            new BattleSpotSpec(5, "Left Deep 5PT", 5, true, false, 86, -3.70, 2.52, 0.95),
            new BattleSpotSpec(6, "Right Deep 5PT", 5, true, false, 86, 3.70, 2.52, 0.95),
            new BattleSpotSpec(7, "Halfcourt 10PT", 10, false, true, 94, 0.00, 2.52, 4.245)
        };

        public static BattleSpotSpec Get(int index)
        {
            int clamped = ((index % All.Length) + All.Length) % All.Length;
            return All[clamped];
        }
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
