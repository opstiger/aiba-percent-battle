using UnityEngine;

namespace AiBA.Runtime
{
    public enum GymCameraPreset
    {
        Match = 0,
        Front = 1,
        SideClear = 2,
        FirstPerson = 3,
        BroadcastCorner = 4,
        PregameOrbit = 5
    }

    public readonly struct ShootingSpotSpec
    {
        public readonly string Name;
        public readonly Vector3 Position;

        public ShootingSpotSpec(string name, Vector3 position)
        {
            Name = name;
            Position = position;
        }
    }

    /// <summary>
    /// Metric court, hoop, and Rack Rush spot reference locked to web baseline v2.49.16 (71d3509).
    /// Uses Three.js-aligned meter coordinates with attack direction (0, 0, -1).
    /// </summary>
    public static class TrainingGymConfig
    {
        public const float CourtWidth = 15.24f;
        public const float CourtLength = 28.65f;
        public const float HalfWidth = 7.62f;
        public const float NearBaselineZ = -9.58f;
        public const float FarBaselineZ = 19.07f;
        public const float CourtCenterZ = 4.745f;

        public static readonly Vector3 AttackDirection = new Vector3(0f, 0f, -1f);
        public static readonly Vector3 HoopCenter = new Vector3(0f, 3.05f, -8.0f);

        // From src/gameplay/ball-physics.js:26 (rim: { R: 0.30, tube: 0.035 })
        public const float RimCenterlineRadius = 0.300f;
        public const float RimTubeRadius = 0.035f;
        public const float RimInnerRadius = 0.265f;
        public const float BallRadius = 0.160f;
        public const float ReferencePlayerHeight = 1.84f;
        public const float ReferenceEyeHeight = 1.78f;

        public static readonly ShootingSpotSpec[] Racks =
        {
            new ShootingSpotSpec("Left Corner", new Vector3(-7.20f, 0f, -6.15f)),
            new ShootingSpotSpec("Left Wing 45", new Vector3(-5.62f, 0f, -2.38f)),
            new ShootingSpotSpec("Top of Key", new Vector3(0.00f, 0f, -0.05f)),
            new ShootingSpotSpec("Right Wing 45", new Vector3(5.62f, 0f, -2.38f)),
            new ShootingSpotSpec("Right Corner", new Vector3(7.20f, 0f, -6.15f))
        };
    }
}
