using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Runtime
{
    [DefaultExecutionOrder(1600)]
    public sealed class TrainingGymCameraRig : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform shooterAnchor;
        [SerializeField] private Transform ballRackAnchor;
        [SerializeField] private Transform ballAnchor;
        [SerializeField] private GymCameraPreset activePreset = GymCameraPreset.Match;
        [SerializeField] private int activeSpotIndex = 2; // Top of Key
        [SerializeField] private float courtGroundY;

        // Ported from src/rendering/core.js (fovForAspect) and src/rendering/camera.js.
        private const float BaseVFov = 68f;
        private const float MaxVFov = 90f;
        private const float FpRise = 0.05f;
        private const float FpBallDuck = 0.23f;
        private const float EyeHeight = 1.78f;
        private const float FpWalkBobHz = 1.1f;   // sin(P.walkT*1.1)*0.05
        private const float FpWalkBobAmp = 0.05f;
        private const float FpBackPull = 0.85f;   // rig.pos.set(e.x-d.x*0.85, ...)

        // ---- Web 球员跟随普通分支（src/rendering/camera.js:506-508）----
        private const float FollowBack = 2.85f;
        private const float FollowHeightBase = 2.18f;
        private const float FollowJumpK = 0.40f;
        private const float FollowLookAhead = 2.45f;
        private const float FollowLookYBase = 1.66f;
        private const float FollowLookJumpK = 0.50f;
        private const float FollowDamp = 6f;

        // ---- Web CAM_SHOULDER = 5｜转播过肩（src/rendering/camera.js:390 SHOULDER_CAM、:391 updateShoulderCamera）----
        private const float ShoulderBackBase = 2.30f;      // back = 2.3 + .6*far
        private const float ShoulderBackFar = 0.60f;
        private const float ShoulderSideBase = 0.82f;      // side = .82*sideK
        private const float ShoulderHeightBase = 1.98f;    // h = 1.98 + .25*far + jump*.3
        private const float ShoulderHeightFar = 0.25f;
        private const float ShoulderJumpK = 0.30f;
        private const float ShoulderLookK = 0.62f;         // look = P + (HOOP-P)*k
        private const float ShoulderLookYBase = 1.55f;     // 1.55 + (HOOP.y-1.55)*.55
        private const float ShoulderLookYHoopK = 0.55f;
        private const float ShoulderSideBlendK = 1.1f;     // sideK += (side-sideK)*(1-exp(-1.1*dt))
        private const float ShoulderLiftK = 0.25f;         // lift = clamp((ballY-HOOP.y)*.25, 0, .8)
        private const float ShoulderLiftMax = 0.80f;
        private const float ShoulderLiftBlendK = 3f;
        private const float ShoulderSwayAMag = 0.22f;      // sin(t*.31)*.22 + sin(t*.173+1.3)*.1
        private const float ShoulderSwayBMag = 0.10f;
        private const float ShoulderBobAMag = 0.07f;       // sin(t*.23+.7)*.07 + sin(t*.127)*.035
        private const float ShoulderBobBMag = 0.035f;
        private const float ShoulderDollyMag = 0.25f;      // sin(t*.151+2.1)*.25
        private const float ShoulderSideHysteresis = 0.8f; // P.pos.x>.8 -> +1，<-.8 -> -1
        private const float ShoulderDampMoving = 2.2f;
        private const float ShoulderDampIdle = 1.6f;

        // ---- Web 自定义镜头槽（src/rendering/camera.js:48 normalizeCustomCameraView、:135 customCameraTarget）----
        private const string CustomCameraPrefsKey = "aiba_custom_camera_views_v1";
        private const int CustomCameraCount = 2;
        private const float CustomCamMatMinDistance = 2f;
        private const float CustomCamMatPlayerDistance = 12f;
        private const float CustomCamMinPitch = -0.28f;
        private const float CustomCamMaxPitch = 1.12f;
        private const float CustomCamMinTargetY = 0.72f;
        private const float CustomCamMaxTargetY = 2.15f;
        private const float CustomCamDefaultYaw = Mathf.PI;
        private const float CustomCamDefaultPitch = 0.22f;
        private const float CustomCamDefaultDistance = 4.4f;
        private const float CustomCamDefaultTargetY = 1.12f;
        private const float CustomCamLookJumpK = 0.22f;    // ly = focusY + P.jump*.22
        private const float CustomCamDamp = 6.5f;

        /// <summary>
        /// Web 正式轮换表：<c>availableCameraModes()</c> 在训练馆（非 flowerCourt / walkingCastle）返回
        /// <c>[0, 1, 2, CAM_SHOULDER]</c>，再把存在的自定义槽 <c>3+i</c> 依次 push 进来，
        /// 最终循环顺序为 <c>[0, 1, 2, 5, 3, 4]</c> —— 共 6 项。
        /// </summary>
        private static readonly GymCameraPreset[] WebCameraCycle =
        {
            GymCameraPreset.FirstPerson,      // Web CAM.mode 0
            GymCameraPreset.Match,            // Web CAM.mode 1（球员跟随）
            GymCameraPreset.BroadcastCorner,  // Web CAM.mode 2（转播视角）
            GymCameraPreset.Shoulder,         // Web CAM_SHOULDER 5（转播过肩）
            GymCameraPreset.CustomViewA,      // Web CAM.mode 3（自定义视角 1）
            GymCameraPreset.CustomViewB       // Web CAM.mode 4（自定义视角 2）
        };

        private struct CustomCameraView
        {
            public float yaw;
            public float pitch;
            public float distance;
            public float targetY;

            public static CustomCameraView Default => new CustomCameraView
            {
                yaw = CustomCamDefaultYaw,
                pitch = CustomCamDefaultPitch,
                distance = CustomCamDefaultDistance,
                targetY = CustomCamDefaultTargetY
            };

            public CustomCameraView Normalized()
            {
                var view = this;
                view.pitch = Mathf.Clamp(view.pitch, CustomCamMinPitch, CustomCamMaxPitch);
                view.distance = Mathf.Clamp(view.distance, CustomCamMatMinDistance, CustomCamMatPlayerDistance);
                view.targetY = Mathf.Clamp(view.targetY, CustomCamMinTargetY, CustomCamMaxTargetY);
                if (float.IsNaN(view.yaw) || float.IsInfinity(view.yaw)) view.yaw = CustomCamDefaultYaw;
                return view;
            }
        }

        // 转播过肩运行态（SHOULDER_CAM = {t:0, side:1, sideK:1, lift:0}）
        private float shoulderT;
        private float shoulderSide = 1f;
        private float shoulderSideK = 1f;
        private float shoulderLift;
        // 自定义槽（customCameraSlots = [null, null]）
        private readonly CustomCameraView[] customCameraSlots = new CustomCameraView[CustomCameraCount];
        private bool customCameraLoaded;

        /// <summary>行走相位（Web <c>P.walkT</c>），由外部每帧写入；0 表示未行走。</summary>
        [SerializeField] private float walkPhase;
        /// <summary>眼位下压量（Web <c>P.eyeDip</c>），训练馆无蹲伏时为 0。</summary>
        [SerializeField] private float eyeDip;
        /// <summary>竞争玩法（Web G.mode ∈ battle/contest）：只有此时球员锁定镜头才按距离算 farMix。</summary>
        [SerializeField] private bool competitiveMode;

        private float orbitAngle;
        private Vector3 rigPosition;
        private Vector3 rigLook;
        private bool rigReady;
        private bool snapNext = true;
        private float fpLookY = float.NaN;

        private Transform lastShotAnchor;
        private bool restoreRack;
        private bool customPregameActive;
        private Vector3 customPregamePos;
        private Vector3 customPregameLook;
        private float customPregameFov = 50f;

        private static readonly List<Vector3> framePoints = new List<Vector3>(24);

        public GymCameraPreset ActivePreset => activePreset;
        public bool IsFirstPerson => activePreset == GymCameraPreset.FirstPerson;
        /// <summary>
        /// 与 Web <c>CAM.names</c>（src/rendering/camera.js:31）同名的镜头标签；
        /// 仅 <see cref="GymCameraPreset.Front"/> / <see cref="GymCameraPreset.SideClear"/> 为 Unity 调试机位。
        /// </summary>
        public string ActivePresetLabel => activePreset switch
        {
            GymCameraPreset.FirstPerson => "第一人称",
            GymCameraPreset.BroadcastCorner => "转播视角",
            GymCameraPreset.Shoulder => "转播过肩",
            GymCameraPreset.CustomViewA => "自定义视角 1",
            GymCameraPreset.CustomViewB => "自定义视角 2",
            GymCameraPreset.PregameOrbit => "Pregame Orbit",
            GymCameraPreset.Front => "Front",
            GymCameraPreset.SideClear => "Side Clear",
            _ => "球员跟随"
        };

        /// <summary>Unity 预设 → Web <c>CAM.mode</c> 的 1:1 映射（门禁与对拍用）。</summary>
        public static int WebCameraModeOf(GymCameraPreset preset) => preset switch
        {
            GymCameraPreset.FirstPerson => 0,
            GymCameraPreset.Match => 1,
            GymCameraPreset.BroadcastCorner => 2,
            GymCameraPreset.CustomViewA => 3,
            GymCameraPreset.CustomViewB => 4,
            GymCameraPreset.Shoulder => 5,
            _ => -1 // Unity 调试机位，Web 无对应 mode
        };

        /// <summary>正式轮换表（Web 顺序 <c>[0,1,2,5,3,4]</c>），调试机位不在其中。</summary>
        public static IReadOnlyList<GymCameraPreset> CameraCycle => WebCameraCycle;

        public int ActiveSpotIndex => activeSpotIndex;
        public string ActiveSpotName => TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Name;

        private Transform ActiveAnchor => lastShotAnchor != null ? lastShotAnchor : shooterAnchor;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }
            UpdateCamera(0f, true);
        }

        private void LateUpdate()
        {
            UpdateCamera(Mathf.Min(Time.unscaledDeltaTime, 0.05f), false);
        }

        public void SetShooterAnchor(Transform anchor)
        {
            if (anchor == null || anchor == shooterAnchor) return;
            if (shooterAnchor != null) SetShooterRenderersVisible(true);
            shooterAnchor = anchor;
            SetShooterRenderersVisible(!IsFirstPerson);
            snapNext = true;
            UpdateCamera(0f, true);
        }

        public void SetCustomPregameCamera(Vector3 position, Vector3 lookTarget, float fov)
        {
            customPregameActive = true;
            customPregamePos = position;
            customPregameLook = lookTarget;
            customPregameFov = Mathf.Clamp(fov, 26f, 85f);
            UpdateCamera(0f, true);
        }

        public void ClearCustomPregameCamera()
        {
            if (!customPregameActive) return;
            customPregameActive = false;
            snapNext = true;
            UpdateCamera(0f, true);
        }

        public void SetBallAnchor(Transform anchor)
        {
            ballAnchor = anchor;
        }

        public void SetLastShotAnchor(Transform anchor)
        {
            if (anchor == lastShotAnchor) return;
            if (lastShotAnchor != null) SetShooterRenderersVisible(true);
            if (ballRackAnchor != null)
            {
                if (anchor != null && lastShotAnchor == null)
                {
                    restoreRack = ballRackAnchor.gameObject.activeSelf;
                    ballRackAnchor.gameObject.SetActive(false);
                }
                else if (anchor == null && restoreRack)
                    ballRackAnchor.gameObject.SetActive(true);
            }
            lastShotAnchor = anchor;
            ballAnchor = null;
            snapNext = true;
            SetShooterRenderersVisible(!IsFirstPerson);
            UpdateCamera(0f, true);
        }

        public void SetCameraPreset(GymCameraPreset preset)
        {
            activePreset = preset;
            fpLookY = float.NaN;
            snapNext = true;
            SetShooterRenderersVisible(preset != GymCameraPreset.FirstPerson);
            UpdateCamera(0f, true);
        }

        /// <summary>
        /// 按 Web <c>cycleCam()</c>（src/rendering/camera.js:111）在 6 项正式轮换表内推进：
        /// 第一人称 → 球员跟随 → 转播视角 → 转播过肩 → 自定义视角 1 → 自定义视角 2 → 回到起点。
        /// 若当前停在 Unity 调试机位，则回到轮换表首项。
        /// </summary>
        public void CycleCameraPreset()
        {
            int index = System.Array.IndexOf(WebCameraCycle, activePreset);
            GymCameraPreset next = index < 0
                ? WebCameraCycle[0]
                : WebCameraCycle[(index + 1) % WebCameraCycle.Length];
            SetCameraPreset(next);
        }

        private void SetShooterRenderersVisible(bool visible)
        {
            var anchor = lastShotAnchor != null ? lastShotAnchor : shooterAnchor;
            if (anchor == null) return;
            foreach (var renderer in anchor.GetComponentsInChildren<Renderer>(true))
            {
                // Never hide held basketball if it is attached under the active shooter anchor
                if (!visible && (renderer.name.IndexOf("Basketball", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 renderer.name.IndexOf("HeldBall", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;
                renderer.enabled = visible;
            }
        }

        public void SetSpotIndex(int index, bool applyAnchors = true)
        {
            int count = TrainingGymConfig.Racks.Length;
            activeSpotIndex = ((index % count) + count) % count;
            if (applyAnchors) ApplySpotAndCamera();
        }

        public void NextSpot()
        {
            SetSpotIndex(activeSpotIndex + 1);
        }

        private void ApplySpotAndCamera()
        {
            Vector3 spot = TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;
            Vector3 toHoop = TrainingGymConfig.HoopCenter - spot;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.0001f) toHoop = TrainingGymConfig.AttackDirection;
            toHoop.Normalize();

            if (shooterAnchor != null)
            {
                shooterAnchor.position = spot;
                shooterAnchor.rotation = Quaternion.LookRotation(toHoop, Vector3.up);
            }

            if (ballRackAnchor != null)
            {
                TrainingGymConfig.RackMount(spot, 1, out var rackPosition, out var rackRotation);
                ballRackAnchor.SetPositionAndRotation(rackPosition, rackRotation);
            }

            snapNext = true;
            UpdateCamera(0f, true);
        }

        private void UpdateCamera(float dt, bool forceSnap)
        {
            if (targetCamera == null) return;

            if (customPregameActive)
            {
                targetCamera.fieldOfView = customPregameFov;
                targetCamera.transform.position = customPregamePos;
                Vector3 d = customPregameLook - customPregamePos;
                if (d.sqrMagnitude > 1e-6f)
                    targetCamera.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
                rigPosition = customPregamePos;
                rigLook = customPregameLook;
                rigReady = true;
                return;
            }

            Vector3 spot = lastShotAnchor != null ? lastShotAnchor.position : shooterAnchor != null
                ? shooterAnchor.position
                : TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;

            Vector3 forward = TrainingGymConfig.HoopCenter - spot;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = TrainingGymConfig.AttackDirection;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            bool isPortrait = Screen.height > Screen.width;

            switch (activePreset)
            {
                case GymCameraPreset.Match:
                    UpdateMatchCamera(dt, forceSnap);
                    break;
                case GymCameraPreset.FirstPerson:
                    UpdateFirstPersonCamera(dt);
                    break;
                case GymCameraPreset.BroadcastCorner:
                    UpdateBroadcastCamera(dt, forceSnap);
                    break;
                case GymCameraPreset.Shoulder:
                    UpdateShoulderCamera(dt, forceSnap);
                    break;
                case GymCameraPreset.CustomViewA:
                    UpdateCustomViewCamera(0, dt, forceSnap);
                    break;
                case GymCameraPreset.CustomViewB:
                    UpdateCustomViewCamera(1, dt, forceSnap);
                    break;
                case GymCameraPreset.PregameOrbit:
                    UpdateOrbitCamera();
                    break;
                default:
                    UpdateCloseupCamera(forceSnap);
                    break;
            }
        }

        /// <summary>
        /// Web <c>CAM.mode 1</c>｜球员跟随（src/rendering/camera.js:490-508）。
        /// 训练馆只有普通分支，公式为 <c>pos = P − d*2.85, y = 2.18 + jump*.4</c>、
        /// <c>look = P + d*2.45, y = 1.66 + jump*.5</c>、<c>dampRig(dt, 6)</c>；
        /// 竞争玩法（Web G.mode ∈ battle/contest）改走 <c>updatePlayerLockCamera</c>（game-flow.js:72），
        /// 只有该模式才按到篮筐距离计算 farMix，普通练习 farMix 恒为 0。
        /// </summary>
        private void UpdateMatchCamera(float dt, bool forceSnap)
        {
            float fov = FovForAspect(targetCamera.aspect);
            Vector3 player = PlayerPosition();
            float jump = CurrentJump();

            if (!competitiveMode)
            {
                Vector3 d = FlatDirectionToHoop(player);
                Vector3 targetPosition = new Vector3(
                    player.x - d.x * FollowBack,
                    FollowHeightBase + jump * FollowJumpK,
                    player.z - d.z * FollowBack);
                Vector3 targetLook = new Vector3(
                    player.x + d.x * FollowLookAhead,
                    FollowLookYBase + jump * FollowLookJumpK,
                    player.z + d.z * FollowLookAhead);
                Commit(targetPosition, targetLook, FollowDamp, fov, dt, forceSnap);
                return;
            }

            Vector3 flatHoop = new Vector3(TrainingGymConfig.HoopCenter.x, 0f, TrainingGymConfig.HoopCenter.z);
            float distance = Vector3.Distance(new Vector3(player.x, 0f, player.z), flatHoop);
            float farMix = Mathf.Clamp01((distance - 7f) / 8f);

            var options = new AutoFrameOptions
            {
                marginX = Mathf.Lerp(1.12f, 1.34f, farMix),
                marginY = Mathf.Lerp(1.12f, 1.28f, farMix),
                minDist = Mathf.Lerp(4.8f, 5.6f, farMix),
                maxDist = Mathf.Lerp(18f, 32f, farMix),
                pad = Mathf.Lerp(0.08f, 0.55f, farMix),
                lookLift = Mathf.Lerp(-0.52f, 0.08f, farMix),
                sideK = Mathf.Lerp(0.28f, 0.44f, farMix),
                backK = Mathf.Lerp(0.92f, 0.82f, farMix),
                heightK = Mathf.Lerp(0.20f, 0.25f, farMix),
                broadcast = false,
                side = 1f
            };

            AutoFrame(player, jump, TrainingGymConfig.AttackDirection, options, fov, targetCamera.aspect,
                out var targetPositionLock, out var targetLookLock);
            Commit(targetPositionLock, targetLookLock, Mathf.Lerp(5.5f, 4.5f, farMix), fov, dt, forceSnap);
        }

        /// <summary>
        /// Web <c>CAM_SHOULDER = 5</c>｜转播过肩（src/rendering/camera.js:390-415
        /// <c>SHOULDER_CAM</c> + <c>updateShoulderCamera</c>）1:1 移植：
        /// <c>dir = normalize(HOOP - P)</c>（平面）、<c>rx = -dir.z, rz = dir.x</c>（球员右手方向）；
        /// <c>far = clamp((dist - 6)/9, 0, 1)</c>、<c>back = 2.3 + .6*far</c>、<c>side = .82*sideK</c>、
        /// <c>h = 1.98 + .25*far + jump*.3</c>；sway (.22/.1) / bob (.07/.035) / dolly (.25) 三个慢周期正弦；
        /// <c>pos = P - dir*(back + dolly) + right*(side + sway)</c>、<c>y = h + bob</c>；
        /// <c>look = lerp(P, HOOP, .62) - right*sway*.2</c>、<c>y = lerp(1.55, HOOP.y, .55) + lift</c>；
        /// 阻尼 <c>G.moving || P.walking ? 2.2 : 1.6</c>。
        /// </summary>
        private void UpdateShoulderCamera(float dt, bool forceSnap)
        {
            float fov = FovForAspect(targetCamera.aspect);
            Vector3 player = PlayerPosition();
            float jump = CurrentJump();

            shoulderT += dt;

            // 站在哪一侧：球员在右半边 → 摄像师在右后方；过中线 ±0.8 内保持上一次取值（滞回）。
            if (player.x > ShoulderSideHysteresis) shoulderSide = 1f;
            else if (player.x < -ShoulderSideHysteresis) shoulderSide = -1f;
            shoulderSideK += (shoulderSide - shoulderSideK) * (1f - Mathf.Exp(-ShoulderSideBlendK * dt));

            Vector3 dir = new Vector3(
                TrainingGymConfig.HoopCenter.x - player.x,
                0f,
                TrainingGymConfig.HoopCenter.z - player.z);
            float dist = Mathf.Max(0.5f, dir.magnitude);
            dir /= dist;

            // 球员右手方向（面朝篮筐）：rx = -dir.z, rz = dir.x
            var right = new Vector3(-dir.z, 0f, dir.x);

            float far = Mathf.Clamp01((dist - 6f) / 9f);
            float back = 2.3f + 0.6f * far;
            float side = 0.82f * shoulderSideK;
            float h = 1.98f + 0.25f * far + jump * 0.3f;

            float t = shoulderT;
            float sway = Mathf.Sin(t * 0.31f) * 0.22f + Mathf.Sin(t * 0.173f + 1.3f) * 0.1f;
            float bob = Mathf.Sin(t * 0.23f + 0.7f) * 0.07f + Mathf.Sin(t * 0.127f) * 0.035f;
            float dolly = Mathf.Sin(t * 0.151f + 2.1f) * 0.25f;

            Vector3 targetPosition = new Vector3(
                player.x - dir.x * (back + dolly) + right.x * (side + sway),
                h + bob,
                player.z - dir.z * (back + dolly) + right.z * (side + sway));

            float liftTarget = 0f;
            Transform ball = ResolveBallAnchor();
            if (ball != null && ball.gameObject.activeInHierarchy && IsBallInFlight(ball))
                liftTarget = Mathf.Clamp(
                    (ball.position.y - TrainingGymConfig.HoopCenter.y) * ShoulderLiftK, 0f, ShoulderLiftMax);
            shoulderLift += (liftTarget - shoulderLift) * (1f - Mathf.Exp(-ShoulderLiftBlendK * dt));

            const float k = 0.62f;
            Vector3 targetLook = new Vector3(
                player.x + (TrainingGymConfig.HoopCenter.x - player.x) * k - right.x * sway * 0.2f,
                Mathf.Lerp(1.55f, TrainingGymConfig.HoopCenter.y, 0.55f) + shoulderLift,
                player.z + (TrainingGymConfig.HoopCenter.z - player.z) * k - right.z * sway * 0.2f);

            bool moving = (player - lastShoulderPlayerPos).sqrMagnitude > 1e-6f || walkPhase > 0.0001f;
            lastShoulderPlayerPos = player;
            Commit(targetPosition, targetLook, moving ? ShoulderDampMoving : ShoulderDampIdle, fov, dt, forceSnap);
        }

        private Vector3 lastShoulderPlayerPos;

        /// <summary>
        /// Web <c>CAM.mode 3/4</c>｜自定义视角槽（src/rendering/camera.js:135-151 customCameraTarget、
        /// :153-161 updateCustomCamera）。训练馆无 walkingCastle，故 <c>wide = 0</c>：
        /// <c>orbitYaw = P.face + yaw</c>、<c>h = cos(pitch)*distance</c>、
        /// <c>focusY = P.y + targetY</c>、<c>pos = (P.x + sin(orbitYaw)*h, focusY + sin(pitch)*distance, P.z + cos(orbitYaw)*h)</c>、
        /// <c>look = (P.x, focusY + jump*.22, P.z)</c>；<c>dampRig(dt, 6.5)</c>。
        /// </summary>
        private void UpdateCustomViewCamera(int slotIndex, float dt, bool forceSnap)
        {
            EnsureCustomCameraSlotsLoaded();
            slotIndex = Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1);
            CustomCameraView view = customCameraSlots[slotIndex].Normalized();

            float fov = FovForAspect(targetCamera.aspect);
            Vector3 player = PlayerPosition();
            float jump = CurrentJump();
            float face = Mathf.Atan2(
                TrainingGymConfig.AttackDirection.x,
                TrainingGymConfig.AttackDirection.z);
            float orbitYaw = face + view.yaw;
            float pitch = view.pitch;
            float h = Mathf.Cos(pitch) * view.distance;
            float focusY = player.y + view.targetY;

            Vector3 targetPosition = new Vector3(
                player.x + Mathf.Sin(orbitYaw) * h,
                focusY + Mathf.Sin(pitch) * view.distance,
                player.z + Mathf.Cos(orbitYaw) * h);
            Vector3 targetLook = new Vector3(player.x, focusY + jump * CustomCamLookJumpK, player.z);

            Commit(targetPosition, targetLook, CustomCamDamp, fov, dt, forceSnap);
        }

        /// <summary>
        /// 行走相位与眼位下压的外部驱动入口（Web <c>P.walkT</c> / <c>P.eyeDip</c>）。
        /// 训练馆在没有行走系统时传 0 即可保持既有取景。
        /// </summary>
        public void SetLocomotionState(float walkT, float dip)
        {
            walkPhase = walkT;
            eyeDip = dip;
        }

        /// <summary>
        /// 竞争玩法开关（Web <c>G.mode ∈ battle / contest</c>）。开启后球员跟随镜头改走
        /// <c>updatePlayerLockCamera</c> 的距离自适应参数；普通练习保持 farMix = 0。
        /// </summary>
        public void SetCompetitiveMode(bool enabled)
        {
            competitiveMode = enabled;
        }

        private void EnsureCustomCameraSlotsLoaded()
        {
            if (customCameraLoaded) return;
            customCameraLoaded = true;
            for (int i = 0; i < CustomCameraCount; i++) customCameraSlots[i] = CustomCameraView.Default;
            string raw = PlayerPrefs.GetString(CustomCameraPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;
            try
            {
                var payload = JsonUtility.FromJson<CustomCameraSlotsPayload>(raw);
                if (payload?.slots == null) return;
                for (int i = 0; i < Mathf.Min(CustomCameraCount, payload.slots.Length); i++)
                {
                    var entry = payload.slots[i];
                    if (entry == null) continue;
                    customCameraSlots[i] = new CustomCameraView
                    {
                        yaw = entry.yaw,
                        pitch = entry.pitch,
                        distance = entry.distance,
                        targetY = entry.targetY
                    }.Normalized();
                }
            }
            catch (System.Exception)
            {
                // 存档损坏时回落默认视角，与 Web loadCustomCameraSlots 的 try/catch 行为一致。
            }
        }

        /// <summary>
        /// 写入自定义视角（等价 Web <c>saveCustomCameraSlots</c>，key 同为
        /// <c>aiba_custom_camera_views_v1</c>），并按 <c>normalizeCustomCameraView</c> 钳制。
        /// </summary>
        public void SetCustomCameraView(int slotIndex, float yaw, float pitch, float distance, float targetY)
        {
            EnsureCustomCameraSlotsLoaded();
            slotIndex = Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1);
            customCameraSlots[slotIndex] = new CustomCameraView
            {
                yaw = yaw,
                pitch = pitch,
                distance = distance,
                targetY = targetY
            }.Normalized();
            SaveCustomCameraSlots();
            if (activePreset == SlotPresetOf(slotIndex)) SetCameraPreset(activePreset);
        }

        public void ResetCustomCameraView(int slotIndex)
        {
            EnsureCustomCameraSlotsLoaded();
            slotIndex = Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1);
            customCameraSlots[slotIndex] = CustomCameraView.Default;
            SaveCustomCameraSlots();
        }

        /// <summary>调镜编辑器可用的自定义槽数量（Web <c>CUSTOM_CAMERA_COUNT</c> = 2）。</summary>
        public static int CustomCameraSlotCount => CustomCameraCount;

        /// <summary>调镜距离下限（Web <c>CUSTOM_CAMERA_DISTANCE.min</c> = 2）。</summary>
        public static float CustomCameraMinDistance => CustomCamMatMinDistance;

        /// <summary>调镜距离上限（Web <c>CUSTOM_CAMERA_DISTANCE.player</c> = 12）。</summary>
        public static float CustomCameraMaxDistance => CustomCamMatPlayerDistance;

        /// <summary>调镜俯仰下限（Web <c>clamp(pitch, -.28, 1.12)</c>）。</summary>
        public static float CustomCameraMinPitch => CustomCamMinPitch;

        /// <summary>调镜俯仰上限（Web <c>clamp(pitch, -.28, 1.12)</c>）。</summary>
        public static float CustomCameraMaxPitch => CustomCamMaxPitch;

        /// <summary>槽位对应的机位预设（0 → 自定义视角 1，1 → 自定义视角 2）。</summary>
        public static GymCameraPreset CustomCameraPresetOf(int slotIndex) => SlotPresetOf(slotIndex);

        /// <summary>
        /// 读取自定义槽当前参数（等价 Web <c>customCameraSlots[slot]</c>，空槽回落到默认值）。
        /// </summary>
        public void GetCustomCameraView(int slotIndex, out float yaw, out float pitch, out float distance, out float targetY)
        {
            EnsureCustomCameraSlotsLoaded();
            CustomCameraView view = customCameraSlots[Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1)].Normalized();
            yaw = view.yaw;
            pitch = view.pitch;
            distance = view.distance;
            targetY = view.targetY;
        }

        /// <summary>
        /// 调镜实时预览：草稿写进内存槽并让当前机位立刻切到该槽，<b>不落 PlayerPrefs</b>
        /// （等价 Web <c>cameraEditor.draft</c> + <c>applyEditorCamera()</c>）。
        /// 保存时调 <see cref="SetCustomCameraView"/> 落盘，取消时用进入前的值再调一次本方法回滚。
        /// </summary>
        public void PreviewCustomCameraView(int slotIndex, float yaw, float pitch, float distance, float targetY)
        {
            EnsureCustomCameraSlotsLoaded();
            slotIndex = Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1);
            customCameraSlots[slotIndex] = new CustomCameraView
            {
                yaw = yaw,
                pitch = pitch,
                distance = distance,
                targetY = targetY
            }.Normalized();
            GymCameraPreset preset = SlotPresetOf(slotIndex);
            if (activePreset != preset) SetCameraPreset(preset);
            else UpdateCamera(0f, true);
        }

        /// <summary>把机位切到指定自定义槽（等价 Web <c>useCustomCameraSlot</c> / <c>setCameraMode(3+slot)</c>）。</summary>
        public void FocusCustomCameraSlot(int slotIndex) =>
            SetCameraPreset(SlotPresetOf(Mathf.Clamp(slotIndex, 0, CustomCameraCount - 1)));

        private static GymCameraPreset SlotPresetOf(int slotIndex) =>
            slotIndex <= 0 ? GymCameraPreset.CustomViewA : GymCameraPreset.CustomViewB;

        private void SaveCustomCameraSlots()
        {
            var payload = new CustomCameraSlotsPayload { slots = new CustomCameraSlotEntry[CustomCameraCount] };
            for (int i = 0; i < CustomCameraCount; i++)
            {
                payload.slots[i] = new CustomCameraSlotEntry
                {
                    yaw = customCameraSlots[i].yaw,
                    pitch = customCameraSlots[i].pitch,
                    distance = customCameraSlots[i].distance,
                    targetY = customCameraSlots[i].targetY
                };
            }
            PlayerPrefs.SetString(CustomCameraPrefsKey, JsonUtility.ToJson(payload));
            PlayerPrefs.Save();
        }

        [System.Serializable]
        private class CustomCameraSlotsPayload
        {
            public CustomCameraSlotEntry[] slots;
        }

        [System.Serializable]
        private class CustomCameraSlotEntry
        {
            public float yaw;
            public float pitch;
            public float distance;
            public float targetY;
        }

        private void UpdateBroadcastCamera(float dt, bool forceSnap)
        {
            float fov = FovForAspect(targetCamera.aspect);
            var options = new AutoFrameOptions
            {
                marginX = 1.4f,
                marginY = 1.3f,
                minDist = 7.5f,
                maxDist = 30f,
                pad = 0.8f,
                lookLift = 0.2f,
                sideK = 0.62f,
                backK = 0.67f,
                heightK = 0.52f,
                broadcast = true,
                side = 1f
            };
            AutoFrame(PlayerPosition(), CurrentJump(), TrainingGymConfig.AttackDirection, options, fov,
                targetCamera.aspect, out var targetPosition, out var targetLook);
            Commit(targetPosition, targetLook, 5f, fov, dt, forceSnap);
        }

        private void UpdateFirstPersonCamera(float dt)
        {
            float fov = FovForAspect(targetCamera.aspect);
            Vector3 player = PlayerPosition();
            float jump = CurrentJump();
            Vector3 face = FlatDirectionToHoop(player);

            // Web 眼位：1.78 + jump，再叠行走起伏 sin(P.walkT*1.1)*0.05 并扣掉蹲伏下压 P.eyeDip
            // （src/rendering/camera.js 第一人称分支）。训练馆无蹲伏，eyeDip 恒 0。
            float bob = Mathf.Sin(walkPhase * FpWalkBobHz) * FpWalkBobAmp;
            Vector3 eye = new Vector3(
                player.x - face.x * 0.25f,
                courtGroundY + EyeHeight + jump + bob - eyeDip,
                player.z - face.z * 0.25f);

            float duck = 0f;
            Transform ball = ResolveBallAnchor();
            bool ballVisible = ball != null && ball.gameObject.activeInHierarchy;
            if (ballVisible)
            {
                float relative = ball.position.y - eye.y;
                duck = Mathf.Clamp01((relative + 0.95f) / 1.09f) * FpBallDuck;
            }

            Vector3 position = new Vector3(
                eye.x - face.x * FpBackPull,
                eye.y + FpRise - duck,
                eye.z - face.z * FpBackPull);

            float targetLookY = TrainingGymConfig.HoopCenter.y + 0.15f;
            if (ballVisible && IsBallInFlight(ball))
                targetLookY = Mathf.Max(targetLookY,
                    TrainingGymConfig.HoopCenter.y + 0.15f + (ball.position.y - TrainingGymConfig.HoopCenter.y) * 0.5f);

            if (float.IsNaN(fpLookY)) fpLookY = targetLookY;
            else fpLookY = Mathf.Lerp(fpLookY, targetLookY, Mathf.Min(1f, dt * 7f));

            Vector3 look = new Vector3(TrainingGymConfig.HoopCenter.x, fpLookY, TrainingGymConfig.HoopCenter.z);

            targetCamera.fieldOfView = fov;
            var cameraTransform = targetCamera.transform;
            cameraTransform.position = position;
            var delta = look - position;
            if (delta.sqrMagnitude > 1e-6f)
                cameraTransform.rotation = Quaternion.LookRotation(delta, Vector3.up);

            rigPosition = position;
            rigLook = look;
            rigReady = true;
            snapNext = false;
        }

        private void UpdateOrbitCamera()
        {
            orbitAngle += Time.unscaledDeltaTime * 0.35f;
            var cameraTransform = targetCamera.transform;
            targetCamera.fieldOfView = 52f;
            cameraTransform.position = new Vector3(
                Mathf.Cos(orbitAngle) * 14.0f,
                6.2f,
                -3.5f + Mathf.Sin(orbitAngle) * 12.0f);
            cameraTransform.LookAt(new Vector3(0f, 2.35f, TrainingGymConfig.HoopCenter.z), Vector3.up);
            rigReady = false;
        }

        private void UpdateCloseupCamera(bool forceSnap)
        {
            Vector3 spot = lastShotAnchor != null ? lastShotAnchor.position : shooterAnchor != null
                ? shooterAnchor.position
                : TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;

            Vector3 toHoop = TrainingGymConfig.HoopCenter - spot;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.0001f) toHoop = TrainingGymConfig.AttackDirection;
            toHoop.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, toHoop).normalized;

            var cameraTransform = targetCamera.transform;
            switch (activePreset)
            {
                case GymCameraPreset.Front:
                    targetCamera.fieldOfView = 42f;
                    cameraTransform.position = spot + toHoop * 3.2f + Vector3.up * 1.15f;
                    cameraTransform.LookAt(spot + Vector3.up * 1.02f, Vector3.up);
                    break;
                case GymCameraPreset.SideClear:
                    targetCamera.fieldOfView = 44f;
                    cameraTransform.position = spot - right * 3.6f + Vector3.up * 1.00f;
                    cameraTransform.LookAt(spot + Vector3.up * 0.96f, Vector3.up);
                    break;
                default:
                    targetCamera.fieldOfView = 46f;
                    cameraTransform.position = spot - toHoop * 5.2f + right * 4.4f + Vector3.up * 4.1f;
                    cameraTransform.LookAt(Vector3.Lerp(spot + Vector3.up * 1.5f, TrainingGymConfig.HoopCenter, 0.58f), Vector3.up);
                    break;
            }
            rigReady = false;
            if (forceSnap) snapNext = true;
        }

        private void Commit(Vector3 targetPosition, Vector3 targetLook, float damp, float fov, float dt, bool forceSnap)
        {
            targetCamera.fieldOfView = fov;
            if (!rigReady || snapNext || forceSnap || dt <= 0f)
            {
                rigPosition = targetPosition;
                rigLook = targetLook;
                rigReady = true;
                snapNext = false;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-Mathf.Max(0.01f, damp) * dt);
                rigPosition = Vector3.Lerp(rigPosition, targetPosition, blend);
                rigLook = Vector3.Lerp(rigLook, targetLook, blend);
            }

            var cameraTransform = targetCamera.transform;
            cameraTransform.position = rigPosition;
            var delta = rigLook - rigPosition;
            if (delta.sqrMagnitude > 1e-6f)
                cameraTransform.rotation = Quaternion.LookRotation(delta, Vector3.up);
        }

        private Vector3 PlayerPosition()
        {
            var anchor = ActiveAnchor;
            if (anchor != null) return anchor.position;
            return TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;
        }

        private float CurrentJump()
        {
            var anchor = ActiveAnchor;
            if (anchor == null) return 0f;
            return Mathf.Clamp(anchor.position.y - courtGroundY, 0f, 1.2f);
        }

        private Vector3 FlatDirectionToHoop(Vector3 player)
        {
            Vector3 direction = TrainingGymConfig.HoopCenter - player;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = TrainingGymConfig.AttackDirection;
            return direction.normalized;
        }

        private Transform ResolveBallAnchor()
        {
            if (ballAnchor != null && ballAnchor.gameObject.activeInHierarchy) return ballAnchor;
            GameObject found = GameObject.Find("LastShot_Live_Ball");
            if (found == null) found = GameObject.Find("LastShot_Held_Ball");
            if (found == null) found = GameObject.Find("ReferenceBasketball");
            if (found == null) found = GameObject.Find("FlightBasketball");
            if (found != null) ballAnchor = found.transform;
            return ballAnchor;
        }

        private static bool IsBallInFlight(Transform ball)
        {
            string name = ball.name;
            return name.IndexOf("Flight", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Live_Ball", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Replay_Ball", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static float FovForAspect(float aspect)
        {
            float baseHFov = 2f * Mathf.Atan(Mathf.Tan(BaseVFov * 0.5f * Mathf.Deg2Rad) * (16f / 9f));
            float wanted = 2f * Mathf.Atan(Mathf.Tan(baseHFov * 0.5f) / Mathf.Max(0.2f, aspect)) * Mathf.Rad2Deg;
            return Mathf.Max(BaseVFov, Mathf.Min(MaxVFov, wanted));
        }

        private struct AutoFrameOptions
        {
            public float marginX;
            public float marginY;
            public float minDist;
            public float maxDist;
            public float pad;
            public float lookLift;
            public float sideK;
            public float backK;
            public float heightK;
            public bool broadcast;
            public float side;
        }

        /// <summary>
        /// Auto-frames the player and the backboard/rim using frustum-derived distance,
        /// ported from src/rendering/camera.js (autoFrameCam).
        /// </summary>
        private static void AutoFrame(Vector3 player, float jump, Vector3 attackDirection,
            AutoFrameOptions options, float fov, float aspect, out Vector3 position, out Vector3 look)
        {
            Vector3 direction = new Vector3(attackDirection.x, 0f, attackDirection.z);
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.back;
            direction.Normalize();
            Vector3 perpendicular = new Vector3(direction.z, 0f, -direction.x);
            float side = Mathf.Approximately(options.side, 0f) ? 1f : options.side;
            float shoeY = Mathf.Max(0f, jump);
            float headY = 1.9f + jump;
            const float bodyWidth = 0.48f;
            const float bodyDepth = 0.34f;

            framePoints.Clear();
            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    float x = player.x + perpendicular.x * a * bodyWidth + direction.x * b * bodyDepth;
                    float z = player.z + perpendicular.z * a * bodyWidth + direction.z * b * bodyDepth;
                    framePoints.Add(new Vector3(x, shoeY, z));
                    framePoints.Add(new Vector3(x, 1.18f + jump, z));
                    framePoints.Add(new Vector3(x, headY, z));
                }
            }

            Vector3 hoop = TrainingGymConfig.HoopCenter;
            float boardX = 1.12f;
            float boardZ = hoop.z - 0.48f;
            for (int a = -1; a <= 1; a += 2)
            {
                for (int h = 0; h < 2; h++)
                {
                    float y = h == 0 ? 2.62f : 3.88f;
                    framePoints.Add(new Vector3(hoop.x + a * boardX, y, boardZ));
                }
            }
            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    framePoints.Add(new Vector3(hoop.x + a * 0.46f, hoop.y, hoop.z + b * 0.18f));
                }
            }

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            foreach (var point in framePoints)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            Vector3 center = (min + max) * 0.5f;
            center.y += options.lookLift;

            Vector3 back = new Vector3(
                -direction.x * options.backK + perpendicular.x * side * options.sideK,
                options.heightK,
                -direction.z * options.backK + perpendicular.z * side * options.sideK).normalized;
            Vector3 forward = -back;
            Vector3 right = Vector3.Cross(forward, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, forward).normalized;

            float vFov = fov * Mathf.Deg2Rad;
            float safeAspect = Mathf.Max(0.05f, aspect);
            float tanH = Mathf.Tan(vFov * 0.5f) * safeAspect;
            float tanV = Mathf.Tan(vFov * 0.5f);
            if (Mathf.Abs(tanH) < 0.001f) tanH = 0.5f;
            if (Mathf.Abs(tanV) < 0.001f) tanV = 0.5f;

            float distance = 0f;
            foreach (var point in framePoints)
            {
                Vector3 offset = point - center;
                float x = Vector3.Dot(offset, right);
                float y = Vector3.Dot(offset, up);
                float z = Vector3.Dot(offset, forward);
                distance = Mathf.Max(distance,
                    Mathf.Abs(x) * options.marginX / tanH - z,
                    Mathf.Abs(y) * options.marginY / tanV - z);
            }
            if (float.IsNaN(distance) || float.IsInfinity(distance)) distance = options.minDist;
            distance = Mathf.Clamp(distance + options.pad, options.minDist, options.maxDist);

            position = center + back * distance;
            look = center;
        }
    }
}
