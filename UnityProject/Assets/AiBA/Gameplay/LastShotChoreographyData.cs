using System;
namespace AiBA.Gameplay
{
    /// <summary>Actor paths transcribed from frozen Web v2.49.16 Last Shot choreography.</summary>
    public static class LastShotChoreographyData
    {
        public static LastShotActorTrack[] For(string challengeId)
        {
            switch (challengeId)
            {
                case "ls-tribute-finals": return new LastShotActorTrack[]
                {
                    new LastShotActorTrack("ally0", "handler", true, 0.94, new[] { new LastShotWaypoint(0, 0.2, 3.8), new LastShotWaypoint(0.7, 1.5, 2.2), new LastShotWaypoint(1.5, -0.6, 0.6), new LastShotWaypoint(2.3, -2.6, -0.4), new LastShotWaypoint(3.1, -1.4, -1.9), new LastShotWaypoint(3.9, -2.8, -3), new LastShotWaypoint(4.6, -2.9, -3.4) }),
                    new LastShotActorTrack("ally1", "spacer", true, 0.99, new[] { new LastShotWaypoint(0, -6.4, -4), new LastShotWaypoint(1.6, -7.2, -6.2), new LastShotWaypoint(3, -5.6, -6.8), new LastShotWaypoint(4.6, -7.1, -6) }),
                    new LastShotActorTrack("ally2", "spacer", true, 1.04, new[] { new LastShotWaypoint(0, -4, 1.2), new LastShotWaypoint(1.7, -5.4, -1.4), new LastShotWaypoint(3.2, -4.2, -2.6), new LastShotWaypoint(4.6, -5.2, -0.9) }),
                    new LastShotActorTrack("ally3", "big", true, 1.12, new[] { new LastShotWaypoint(0, -0.8, -5.6), new LastShotWaypoint(1.8, 0.6, -6.8), new LastShotWaypoint(3.2, -0.4, -7), new LastShotWaypoint(4.6, 0.6, -6.8) }),
                    new LastShotActorTrack("foe0", "onBall", false, 1.02, new[] { new LastShotWaypoint(0, 6.2, -4.2), new LastShotWaypoint(2.6, 5.6, -5.4), new LastShotWaypoint(3.8, 5.4, -5.6), new LastShotWaypoint(4.6, 5.45, -4.9), new LastShotWaypoint(6.2, 5.48, -4.36) }),
                    new LastShotActorTrack("foe1", "onHandler", false, 0.96, new[] { new LastShotWaypoint(0, 0.5, 2.75), new LastShotWaypoint(0.7, 1.35, 1.15), new LastShotWaypoint(1.5, -0.5, -0.45), new LastShotWaypoint(2.3, -2.5, -1.45), new LastShotWaypoint(3.1, -1.3, -2.95), new LastShotWaypoint(3.9, -2.7, -4.05), new LastShotWaypoint(4.6, -2.8, -4.45) }),
                    new LastShotActorTrack("foe2", "help", false, 1.06, new[] { new LastShotWaypoint(0, -0.2, -4.4), new LastShotWaypoint(1.8, -1.2, -5.6), new LastShotWaypoint(2.8, -2.4, -4.9), new LastShotWaypoint(3.6, -3.85, -4.35), new LastShotWaypoint(4.6, -4.05, -4.25) }),
                    new LastShotActorTrack("foe3", "wing", false, 1.01, new[] { new LastShotWaypoint(0, -5.2, -2.6), new LastShotWaypoint(1.6, -6.4, -5.3), new LastShotWaypoint(3, -4.9, -6), new LastShotWaypoint(4.6, -6.3, -5.2) }),
                    new LastShotActorTrack("foe4", "rim", false, 1.14, new[] { new LastShotWaypoint(0, -0.45, -6.7), new LastShotWaypoint(0.8, -0.06, -7.33), new LastShotWaypoint(1.8, -0.4, -7.5), new LastShotWaypoint(3.2, -1.4, -7.5), new LastShotWaypoint(4.6, -0.4, -7.5) }),
                };
                case "ls-game-seven": return new LastShotActorTrack[]
                {
                    new LastShotActorTrack("ally0", "handler", true, 0.95, new[] { new LastShotWaypoint(0, -0.4, 3.2), new LastShotWaypoint(0.8, 1.8, 1.6), new LastShotWaypoint(1.7, 3.6, -0.6), new LastShotWaypoint(2.6, 5, -2.8), new LastShotWaypoint(3.4, 5.8, -4.6), new LastShotWaypoint(4.2, 5.6, -5.2) }),
                    new LastShotActorTrack("ally1", "spacer", true, 1, new[] { new LastShotWaypoint(0, -6, -3.4), new LastShotWaypoint(1.5, -6.9, -5.8), new LastShotWaypoint(2.9, -5.4, -6.4), new LastShotWaypoint(4.2, -6.8, -5.6) }),
                    new LastShotActorTrack("ally2", "spacer", true, 1.03, new[] { new LastShotWaypoint(0, -4.6, 0.8), new LastShotWaypoint(1.6, -5.8, -1.8), new LastShotWaypoint(3, -4.6, -3), new LastShotWaypoint(4.2, -5.6, -1.4) }),
                    new LastShotActorTrack("ally3", "big", true, 1.13, new[] { new LastShotWaypoint(0, -1.6, -5.4), new LastShotWaypoint(1.8, -2.4, -6.9), new LastShotWaypoint(3.2, -1.4, -7.1), new LastShotWaypoint(4.2, -2.2, -6.7) }),
                    new LastShotActorTrack("foe0", "onBall", false, 1.03, new[] { new LastShotWaypoint(0, -2.6, 1.6), new LastShotWaypoint(2.2, -2.9, 0.4), new LastShotWaypoint(3.4, -2.6, -0.6), new LastShotWaypoint(4.2, -2.2, -1.2), new LastShotWaypoint(6, -1.9, -1.5) }),
                    new LastShotActorTrack("foe1", "onHandler", false, 0.97, new[] { new LastShotWaypoint(0, -0.3, 2.2), new LastShotWaypoint(0.8, 1.6, 0.6), new LastShotWaypoint(1.7, 3.2, -1.5), new LastShotWaypoint(2.6, 4.4, -3.6), new LastShotWaypoint(3.4, 5, -5.3), new LastShotWaypoint(4.2, 4.8, -5.9) }),
                    new LastShotActorTrack("foe2", "help", false, 1.07, new[] { new LastShotWaypoint(0, 2.2, -5.6), new LastShotWaypoint(1.6, 3.4, -6.2), new LastShotWaypoint(2.8, 4.8, -6.4), new LastShotWaypoint(3.6, 6.2, -6.2), new LastShotWaypoint(4.2, 6.5, -6) }),
                    new LastShotActorTrack("foe3", "wing", false, 1.02, new[] { new LastShotWaypoint(0, -4.9, -2), new LastShotWaypoint(1.6, -6.1, -4.9), new LastShotWaypoint(3, -4.7, -5.6), new LastShotWaypoint(4.2, -6, -4.8) }),
                    new LastShotActorTrack("foe4", "rim", false, 1.15, new[] { new LastShotWaypoint(0, -1.25, -6.55), new LastShotWaypoint(1.8, -1.9, -7.9), new LastShotWaypoint(3.2, -1, -8.1), new LastShotWaypoint(4.2, -1.75, -7.8) }),
                };
                case "ls-corner-buried": return new LastShotActorTrack[]
                {
                    new LastShotActorTrack("ally0", "handler", true, 0.96, new[] { new LastShotWaypoint(0, 0.6, 2.6), new LastShotWaypoint(0.9, 0.2, 0.4), new LastShotWaypoint(1.8, -0.8, -1.8), new LastShotWaypoint(2.7, -2, -3.6), new LastShotWaypoint(3.6, -3, -4.6) }),
                    new LastShotActorTrack("ally1", "spacer", true, 1.01, new[] { new LastShotWaypoint(0, 5.6, -2.2), new LastShotWaypoint(1.4, 6.6, -4.6), new LastShotWaypoint(2.6, 5.4, -5.6), new LastShotWaypoint(3.6, 6.4, -4.4) }),
                    new LastShotActorTrack("ally2", "spacer", true, 1.05, new[] { new LastShotWaypoint(0, 4.2, 1.4), new LastShotWaypoint(1.5, 5.4, -0.8), new LastShotWaypoint(2.6, 4.4, -2.2), new LastShotWaypoint(3.6, 5.2, -0.6) }),
                    new LastShotActorTrack("ally3", "big", true, 1.12, new[] { new LastShotWaypoint(0, 1.8, -5.2), new LastShotWaypoint(1.6, 2.6, -6.6), new LastShotWaypoint(2.8, 1.6, -7), new LastShotWaypoint(3.6, 2.4, -6.6) }),
                    new LastShotActorTrack("foe0", "onBall", false, 1.04, new[] { new LastShotWaypoint(0, -5.6, -0.4), new LastShotWaypoint(1.8, -5.9, -1.4), new LastShotWaypoint(2.8, -5.8, -2.2), new LastShotWaypoint(3.6, -5.6, -2.8), new LastShotWaypoint(5.2, -5.5, -3.2) }),
                    new LastShotActorTrack("foe1", "onHandler", false, 0.98, new[] { new LastShotWaypoint(0, 0.5, 1.55), new LastShotWaypoint(0.9, 0.15, -0.65), new LastShotWaypoint(1.8, -0.7, -2.85), new LastShotWaypoint(2.7, -1.85, -4.65), new LastShotWaypoint(3.6, -2.8, -5.65) }),
                    new LastShotActorTrack("foe2", "help", false, 1.08, new[] { new LastShotWaypoint(0, -2.4, -5.8), new LastShotWaypoint(1.4, -2.8, -5.4), new LastShotWaypoint(2.4, -3.2, -4.6), new LastShotWaypoint(3.6, -4.1, -4.1) }),
                    new LastShotActorTrack("foe3", "wing", false, 1.03, new[] { new LastShotWaypoint(0, 4.6, -1.2), new LastShotWaypoint(1.4, 5.6, -3.7), new LastShotWaypoint(2.6, 4.5, -4.8), new LastShotWaypoint(3.6, 5.5, -3.6) }),
                    new LastShotActorTrack("foe4", "rim", false, 1.16, new[] { new LastShotWaypoint(0, 1.5, -6.35), new LastShotWaypoint(1.6, 2.1, -7.75), new LastShotWaypoint(2.8, 1.2, -8.1), new LastShotWaypoint(3.6, 1.9, -7.75) }),
                };
                case "ls-tmac-35s": return new LastShotActorTrack[]
                {
                    new LastShotActorTrack("ally0", "handler", true, 1.18, new[] { new LastShotWaypoint(0, 2.5, -10.5), new LastShotWaypoint(1.2, 2.5, -10.5), new LastShotWaypoint(2.2, 2.2, -10.2), new LastShotWaypoint(3.2, 1.6, -9.8) }),
                    new LastShotActorTrack("ally1", "spacer", true, 1, new[] { new LastShotWaypoint(0, 5.5, -7.2), new LastShotWaypoint(1.2, 5.5, -6.1), new LastShotWaypoint(2.4, 5.5, -6.1) }),
                    new LastShotActorTrack("ally2", "spacer", true, 1.06, new[] { new LastShotWaypoint(0, -6.8, -11.7), new LastShotWaypoint(2, -6.8, -11.7) }),
                    new LastShotActorTrack("ally3", "spacer", true, 1.02, new[] { new LastShotWaypoint(0, 6.8, -11.7), new LastShotWaypoint(2, 6.8, -11.7) }),
                    new LastShotActorTrack("foe0", "onBall", false, 1.02, new[] { new LastShotWaypoint(0, -3.6, -5.8), new LastShotWaypoint(1.4, -1.8, -5.8), new LastShotWaypoint(2.4, 1, -5.1), new LastShotWaypoint(3.2, 1, -5.1) }),
                    new LastShotActorTrack("foe1", "onHandler", false, 1, new[] { new LastShotWaypoint(0, 0.5, 2.3), new LastShotWaypoint(0.9, 1.1, 0.8), new LastShotWaypoint(1.9, 2, -0.7), new LastShotWaypoint(3, 2.5, -1.7) }, marksActorId: "ally1"),
                    new LastShotActorTrack("foe2", "help", false, 1.13, new[] { new LastShotWaypoint(0, 0.2, -5.6), new LastShotWaypoint(1.1, -0.1, -3.4), new LastShotWaypoint(2.1, 0.1, -2.5), new LastShotWaypoint(3, 0.3, -4.8) }),
                    new LastShotActorTrack("foe3", "wing", false, 0.94, new[] { new LastShotWaypoint(0, -4.9, -2.7), new LastShotWaypoint(1.2, -5.6, -4.4), new LastShotWaypoint(2.2, -5, -5.2), new LastShotWaypoint(3, -5.5, -4.2) }, marksActorId: "ally2"),
                    new LastShotActorTrack("foe4", "rim", false, 1.01, new[] { new LastShotWaypoint(0, 4.3, -2.2), new LastShotWaypoint(1.2, 5.1, -4), new LastShotWaypoint(2.2, 4.5, -5), new LastShotWaypoint(3, 5.2, -3.9) }),
                };
                case "ls-offball": return new LastShotActorTrack[]
                {
                    new LastShotActorTrack("ally0", "handler", true, 0.95, new[] { new LastShotWaypoint(0, 3.8, -2.4), new LastShotWaypoint(1.4, 5.6, -3.6), new LastShotWaypoint(3, 4.7, -4.4), new LastShotWaypoint(4.6, 3.8, -3.6), new LastShotWaypoint(6.1, 5.5, -2.8), new LastShotWaypoint(8, 4.2, -4), new LastShotWaypoint(10, 3.4, -3.3), new LastShotWaypoint(12, 4.4, -2.5) }),
                    new LastShotActorTrack("ally1", "spacer", true, 1, new[] { new LastShotWaypoint(0, -6, -3.4), new LastShotWaypoint(1.5, -6.9, -5.8), new LastShotWaypoint(2.9, -5.4, -6.4), new LastShotWaypoint(4.2, -6.8, -5.6) }),
                    new LastShotActorTrack("ally2", "spacer", true, 1.03, new[] { new LastShotWaypoint(0, -4.6, 0.8), new LastShotWaypoint(1.6, -5.8, -1.8), new LastShotWaypoint(3, -4.6, -3), new LastShotWaypoint(4.2, -5.6, -1.4) }),
                    new LastShotActorTrack("ally3", "big", true, 1.13, new[] { new LastShotWaypoint(0, -1.6, -5.4), new LastShotWaypoint(1.8, -2.4, -6.9), new LastShotWaypoint(3.2, -1.4, -7.1), new LastShotWaypoint(4.2, -2.2, -6.7) }),
                    new LastShotActorTrack("foe0", "onBall", false, 1.03, new[] { new LastShotWaypoint(0, 0.45, -1.38) }),
                    new LastShotActorTrack("foe1", "onHandler", false, 0.97, new[] { new LastShotWaypoint(0, -0.3, 2.2), new LastShotWaypoint(0.8, 1.6, 0.6), new LastShotWaypoint(1.7, 3.2, -1.5), new LastShotWaypoint(2.6, 4.4, -3.6), new LastShotWaypoint(3.4, 5, -5.3), new LastShotWaypoint(4.2, 4.8, -5.9) }),
                    new LastShotActorTrack("foe2", "help", false, 1.07, new[] { new LastShotWaypoint(0, 2.2, -5.6), new LastShotWaypoint(1.6, 3.4, -6.2), new LastShotWaypoint(2.8, 4.8, -6.4), new LastShotWaypoint(3.6, 6.2, -6.2), new LastShotWaypoint(4.2, 6.5, -6) }),
                    new LastShotActorTrack("foe3", "wing", false, 1.02, new[] { new LastShotWaypoint(0, -4.9, -2), new LastShotWaypoint(1.6, -6.1, -4.9), new LastShotWaypoint(3, -4.7, -5.6), new LastShotWaypoint(4.2, -6, -4.8) }),
                    new LastShotActorTrack("foe4", "rim", false, 1.15, new[] { new LastShotWaypoint(0, -1.25, -6.55), new LastShotWaypoint(1.8, -1.9, -7.9), new LastShotWaypoint(3.2, -1, -8.1), new LastShotWaypoint(4.2, -1.75, -7.8) }),
                };
                default: throw new ArgumentOutOfRangeException(nameof(challengeId), challengeId, "Unknown Last Shot scenario.");
            }
        }
    }
}
