using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// 训练馆镜头预设。取值本身是 Unity 内部标识，不是 Web 契约；
    /// 与 Web <c>CAM.mode</c> 的 1:1 映射由 <see cref="TrainingGymCameraRig.WebCameraModeOf"/> 承担。
    /// Web 真源 <c>availableCameraModes()</c>（src/rendering/camera.js:83）给出的轮换表是
    /// <c>[0, 1, 2, CAM_SHOULDER, 3, 4]</c> — 即 3 个固定镜头 + 转播过肩 + 2 个自定义槽，共 6 项；
    /// 对应到本枚举的 <see cref="TrainingGymCameraRig.WebCameraCycle"/>。
    /// <see cref="Front"/> / <see cref="SideClear"/> / <see cref="PregameOrbit"/> 是 Unity 自建的
    /// 调试机位，已从正式轮换表下线（Web 无对应镜头）。
    /// </summary>
    public enum GymCameraPreset
    {
        Match = 0,
        Front = 1,
        SideClear = 2,
        FirstPerson = 3,
        BroadcastCorner = 4,
        PregameOrbit = 5,

        /// <summary>Web <c>CAM_SHOULDER = 5</c>｜转播过肩（参与正式轮换）。</summary>
        Shoulder = 6,

        /// <summary>Web <c>CAM.mode = 3</c>｜自定义视角 1（参与正式轮换）。</summary>
        CustomViewA = 7,

        /// <summary>Web <c>CAM.mode = 4</c>｜自定义视角 2（参与正式轮换）。</summary>
        CustomViewB = 8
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
        /// <summary>Web src/rendering/hoop.js BOARD_Z (immutable). Board face center Z.</summary>
        public const float BoardZ = -8.62f;
        /// <summary>Web glass/lunar board center Y (~3.5) at BoardZ.</summary>
        public static readonly Vector3 BoardCenter = new Vector3(0f, 3.5f, BoardZ);

        // Physics collision tube (ball-physics.js:26). Do NOT feed this into visual torus meshes (U-LOOK-01).
        public const float RimCenterlineRadius = 0.300f;
        public const float RimTubeRadius = 0.035f;
        public const float RimInnerRadius = 0.265f; // physics opening = R - physics tube
        /// <summary>Web hoop-dynamics.js:22 visual RIM.tube (1.35cm). Unique visual writer must use this.</summary>
        public const float VisualRimTubeRadius = 0.0135f;
        /// <summary>Web NET.topR (hoop-dynamics.js:280).</summary>
        public const float NetTopRadius = 0.285f;
        /// <summary>Web NET.botR.</summary>
        public const float NetBottomRadius = 0.170f;
        /// <summary>Web NET.depth.</summary>
        public const float NetDepth = 0.460f;
        /// <summary>Web NET.rope.</summary>
        public const float NetRopeRadius = 0.0065f;
        public const int NetCols = 12;
        public const int NetRows = 6;
        public const float BallRadius = 0.160f;
        public const float ReferencePlayerHeight = 1.84f;
        public const float ReferenceEyeHeight = 1.78f;

        // src/rendering/props.js placeRacks: stand 0.80 m to the shooter's side and 0.27 m back.
        public const float RackLateralOffset = 0.80f;
        public const float RackBehindOffset = 0.27f;
        public const float RackStandHeight = 0.45f;

        /// <summary>Web placeRacks pose: stand origin on the floor, local +X aimed at the hoop.</summary>
        public static void RackMount(Vector3 shootingSpot, int rackSide,
            out Vector3 mountPosition, out Quaternion mountRotation)
            => RackMount(shootingSpot, HoopCenter, rackSide, out mountPosition, out mountRotation);

        public static void RackMount(Vector3 shootingSpot, Vector3 hoopCenter, int rackSide,
            out Vector3 mountPosition, out Quaternion mountRotation)
        {
            var dir = hoopCenter - shootingSpot;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-8f) dir = AttackDirection;
            dir.Normalize();

            var perp = new Vector3(dir.z, 0f, -dir.x);
            float side = rackSide < 0 ? -1f : 1f;
            var basePosition = shootingSpot + perp * (side * RackLateralOffset) - dir * RackBehindOffset;

            mountPosition = new Vector3(basePosition.x, RackStandHeight, basePosition.z);
            mountRotation = Quaternion.Euler(0f, Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, 0f);
        }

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
