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
        public string ActivePresetLabel => activePreset switch
        {
            GymCameraPreset.FirstPerson => "1st Person",
            GymCameraPreset.BroadcastCorner => "90s Broadcast",
            GymCameraPreset.PregameOrbit => "Pregame Orbit",
            GymCameraPreset.Front => "Front",
            GymCameraPreset.SideClear => "Side Clear",
            _ => "Match"
        };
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

        public void CycleCameraPreset()
        {
            GymCameraPreset next = activePreset switch
            {
                GymCameraPreset.Match => GymCameraPreset.FirstPerson,
                GymCameraPreset.FirstPerson => GymCameraPreset.BroadcastCorner,
                GymCameraPreset.BroadcastCorner => GymCameraPreset.Front,
                GymCameraPreset.Front => GymCameraPreset.SideClear,
                GymCameraPreset.SideClear => GymCameraPreset.PregameOrbit,
                _ => GymCameraPreset.Match
            };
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

        public void SetSpotIndex(int index)
        {
            int count = TrainingGymConfig.Racks.Length;
            activeSpotIndex = ((index % count) + count) % count;
            ApplySpotAndCamera();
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
                case GymCameraPreset.PregameOrbit:
                    UpdateOrbitCamera();
                    break;
                default:
                    UpdateCloseupCamera(forceSnap);
                    break;
            }
        }

        private void UpdateMatchCamera(float dt, bool forceSnap)
        {
            float fov = FovForAspect(targetCamera.aspect);
            Vector3 player = PlayerPosition();
            float jump = CurrentJump();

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
                out var targetPosition, out var targetLook);
            Commit(targetPosition, targetLook, Mathf.Lerp(5.5f, 4.5f, farMix), fov, dt, forceSnap);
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

            Vector3 eye = new Vector3(
                player.x - face.x * 0.25f,
                courtGroundY + EyeHeight + jump,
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
                eye.x - face.x * 0.85f,
                eye.y + FpRise - duck,
                eye.z - face.z * 0.85f);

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
