using System;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum CharacterContactDrill
    {
        IdlePose = 0,
        ParallelRun = 1,
        CrossOver = 2,
        CloseGuard = 3,
        HardStop = 4,
        CourtEdgeAndBackstop = 5
    }

    [Serializable]
    public struct CharacterContactSample
    {
        public string drill;
        public float timeSec;
        public Vector3 posA;
        public Vector3 posB;
        public float speedA;
        public float speedB;
        public float centerDistanceM;
        public float minAllowedDistanceM;
        public float postResolveOverlapMm;
        public bool bodyContactActive;
        public bool boundaryClampActive;
        public float maxSolePenetrationMm;
    }

    /// <summary>
    /// AVA-02 dual-body movement & contact verification harness.
    /// Covers ParallelRun, CrossOver, CloseGuard, HardStop, and CourtEdgeAndBackstop
    /// for star30 (r=0.34m) and nvidia23 (r=0.38m), resolving capsule separation,
    /// sideline/baseline/backstop bounds, and reporting structured contact telemetry.
    /// </summary>
    public sealed class CharacterLabController : MonoBehaviour
    {
        [SerializeField] private AvatarBodyProfile avatarA; // star30 (65-bone, r=0.34m)
        [SerializeField] private AvatarBodyProfile avatarB; // nvidia23 (35-bone, r=0.38m)
        [SerializeField] private Camera labCamera;
        [SerializeField] private CharacterContactDrill activeDrill = CharacterContactDrill.IdlePose;
        [SerializeField] private int cameraAngleIndex = 0; // 0=Front, 1=Side, 2=Match

        private AvatarShotMotionController motionA;
        private AvatarShotMotionController motionB;

        private float drillTime;
        private Vector3 prevPosA;
        private Vector3 prevPosB;
        private bool hasPrevPos;
        private CharacterContactSample lastSample;

        public CharacterContactSample LastSample => lastSample;
        public CharacterContactDrill ActiveDrill => activeDrill;
        public AvatarBodyProfile AvatarA => avatarA;
        public AvatarBodyProfile AvatarB => avatarB;

        // Backstop stanchion footprint (center=(0, -10.35), half-extents=(0.65m, 1.05m))
        private static readonly Vector2 BackstopCenterXZ = new Vector2(0f, TrainingGymConfig.HoopCenter.z - 2.35f);
        private static readonly Vector2 BackstopHalfExtentsXZ = new Vector2(0.65f, 1.05f);

        private void Awake()
        {
            InitializeIfNeeded();
            SetDrill(activeDrill);
        }

        public void InitializeIfNeeded()
        {
            if (labCamera == null) labCamera = Camera.main;
            if (avatarA != null)
            {
                avatarA.CacheMixamoBones();
                motionA = avatarA.GetComponent<AvatarShotMotionController>();
                if (motionA != null) motionA.InitializeIfNeeded();
            }
            if (avatarB != null)
            {
                avatarB.CacheMixamoBones();
                motionB = avatarB.GetComponent<AvatarShotMotionController>();
                if (motionB != null) motionB.InitializeIfNeeded();
            }
        }

        private void Update()
        {
            StepDrill(Time.deltaTime);
            ApplyCamera();
        }

        public void SetDrill(CharacterContactDrill drill)
        {
            InitializeIfNeeded();
            activeDrill = drill;
            drillTime = 0f;
            hasPrevPos = false;
            StepDrill(0f);
            ApplyCamera();
        }

        public CharacterContactSample StepDrill(float dt)
        {
            InitializeIfNeeded();
            if (avatarA == null || avatarB == null) return default;

            drillTime += Mathf.Max(0f, dt);

            Vector3 desiredA;
            Vector3 desiredB;
            Vector3 lookA = Vector3.back;
            Vector3 lookB = Vector3.back;
            float stridePhaseA = (drillTime * 1.4f) % 1f;
            float stridePhaseB = (drillTime * 1.4f + 0.35f) % 1f;
            AvatarShotPhase poseA = AvatarShotPhase.Backstep;
            AvatarShotPhase poseB = AvatarShotPhase.Backstep;

            switch (activeDrill)
            {
                case CharacterContactDrill.ParallelRun:
                    float zShift = Mathf.Sin(drillTime * 2.0f) * 2.2f;
                    desiredA = new Vector3(-0.68f, 0f, -1.2f + zShift);
                    desiredB = new Vector3(0.68f, 0f, -1.2f + zShift);
                    break;

                case CharacterContactDrill.CrossOver:
                    float crossPhase = Mathf.PingPong(drillTime * 0.65f, 1f);
                    float xA = Mathf.Lerp(-1.45f, 1.45f, crossPhase);
                    float xB = Mathf.Lerp(1.45f, -1.45f, crossPhase);
                    desiredA = new Vector3(xA, 0f, -1.0f);
                    desiredB = new Vector3(xB, 0f, -1.0f + Mathf.Sin(crossPhase * Mathf.PI) * 0.14f);
                    lookA = new Vector3(xA < 0 ? 1f : -1f, 0f, -0.2f).normalized;
                    lookB = new Vector3(xB < 0 ? 1f : -1f, 0f, -0.2f).normalized;
                    break;

                case CharacterContactDrill.CloseGuard:
                    float sway = Mathf.Sin(drillTime * 2.8f) * 0.40f;
                    // Intentionally close (0.58m < 0.72m) to verify real capsule separation
                    desiredA = new Vector3(sway, 0f, -0.80f);
                    desiredB = new Vector3(sway * 0.90f, 0f, -1.36f);
                    lookA = Vector3.back;
                    lookB = Vector3.forward;
                    poseA = AvatarShotPhase.Catch;
                    poseB = AvatarShotPhase.Land;
                    stridePhaseA = 0.5f;
                    stridePhaseB = 0.45f;
                    break;

                case CharacterContactDrill.HardStop:
                    // Sprint for 0.8s (3.8 m/s), then sharp deceleration over 0.25s to complete stop
                    float distA = ComputeHardStopDistance(drillTime, 3.8f, 0.8f, 0.25f);
                    float distB = ComputeHardStopDistance(drillTime, 3.5f, 0.8f, 0.25f);
                    desiredA = new Vector3(-0.65f, 0f, 1.5f - distA);
                    desiredB = new Vector3(0.65f, 0f, 1.5f - distB);
                    bool stopping = drillTime >= 0.8f;
                    poseA = stopping ? AvatarShotPhase.Land : AvatarShotPhase.Backstep;
                    poseB = stopping ? AvatarShotPhase.Land : AvatarShotPhase.Backstep;
                    stridePhaseA = stopping ? Mathf.Clamp01((drillTime - 0.8f) / 0.35f) : (drillTime * 2.2f) % 1f;
                    stridePhaseB = stridePhaseA;
                    break;

                case CharacterContactDrill.CourtEdgeAndBackstop:
                    // Avatar A pushes toward right sideline (+X), Avatar B pushes toward near baseline & backstop (-Z)
                    float push = Mathf.Clamp01(drillTime / 1.2f);
                    desiredA = new Vector3(Mathf.Lerp(5.8f, TrainingGymConfig.HalfWidth + 0.6f, push), 0f, -2.5f);
                    desiredB = new Vector3(0.15f, 0f, Mathf.Lerp(-6.8f, TrainingGymConfig.NearBaselineZ - 0.8f, push));
                    lookA = Vector3.right;
                    lookB = Vector3.back;
                    break;

                default:
                    desiredA = new Vector3(-0.72f, 0f, -0.8f);
                    desiredB = new Vector3(0.72f, 0f, -0.8f);
                    poseA = AvatarShotPhase.Catch;
                    poseB = AvatarShotPhase.Catch;
                    stridePhaseA = 0.5f;
                    stridePhaseB = 0.5f;
                    break;
            }

            // 1. Resolve court boundary & backstop stanchion collision for each body radius
            bool clampedA = ClampToCourtAndBackstop(ref desiredA, avatarA.capsuleRadiusMeters);
            bool clampedB = ClampToCourtAndBackstop(ref desiredB, avatarB.capsuleRadiusMeters);

            // 2. Resolve dual-character capsule separation (rA + rB)
            float minAllowed = avatarA.capsuleRadiusMeters + avatarB.capsuleRadiusMeters;
            Vector2 delta = new Vector2(desiredB.x - desiredA.x, desiredB.z - desiredA.z);
            float rawDist = delta.magnitude;
            bool bodyContact = rawDist < minAllowed + 0.01f;
            if (rawDist < minAllowed)
            {
                float overlap = minAllowed - rawDist;
                Vector2 dir = rawDist > 1e-4f ? delta / rawDist : Vector2.right;
                Vector3 pushVec = new Vector3(dir.x, 0f, dir.y) * (overlap * 0.5f + 0.0005f);
                desiredA -= pushVec;
                desiredB += pushVec;
                // Re-clamp after separation so neither is pushed out of bounds
                clampedA |= ClampToCourtAndBackstop(ref desiredA, avatarA.capsuleRadiusMeters);
                clampedB |= ClampToCourtAndBackstop(ref desiredB, avatarB.capsuleRadiusMeters);
            }

            // 3. Apply skeletal poses & grounding via AvatarShotMotionController
            float maxSolePen = 0f;
            if (motionA != null)
            {
                var telA = motionA.EvaluatePhase(poseA, stridePhaseA, desiredA, Quaternion.LookRotation(lookA, Vector3.up));
                // Keep horizontal position at resolved contact anchor
                avatarA.transform.position = new Vector3(desiredA.x, avatarA.transform.position.y, desiredA.z);
                maxSolePen = Mathf.Max(maxSolePen, telA.solePenetrationMm);
            }
            else
            {
                avatarA.transform.position = desiredA;
                avatarA.transform.rotation = Quaternion.LookRotation(lookA, Vector3.up);
            }

            if (motionB != null)
            {
                var telB = motionB.EvaluatePhase(poseB, stridePhaseB, desiredB, Quaternion.LookRotation(lookB, Vector3.up));
                avatarB.transform.position = new Vector3(desiredB.x, avatarB.transform.position.y, desiredB.z);
                maxSolePen = Mathf.Max(maxSolePen, telB.solePenetrationMm);
            }
            else
            {
                avatarB.transform.position = desiredB;
                avatarB.transform.rotation = Quaternion.LookRotation(lookB, Vector3.up);
            }

            float postDist = Vector2.Distance(
                new Vector2(avatarA.transform.position.x, avatarA.transform.position.z),
                new Vector2(avatarB.transform.position.x, avatarB.transform.position.z)
            );
            float postOverlapMm = Mathf.Max(0f, (minAllowed - postDist) * 1000f);

            float speedA = hasPrevPos && dt > 1e-4f ? Vector2.Distance(new Vector2(desiredA.x, desiredA.z), new Vector2(prevPosA.x, prevPosA.z)) / dt : 0f;
            float speedB = hasPrevPos && dt > 1e-4f ? Vector2.Distance(new Vector2(desiredB.x, desiredB.z), new Vector2(prevPosB.x, prevPosB.z)) / dt : 0f;
            prevPosA = desiredA;
            prevPosB = desiredB;
            hasPrevPos = true;

            lastSample = new CharacterContactSample
            {
                drill = activeDrill.ToString(),
                timeSec = drillTime,
                posA = avatarA.transform.position,
                posB = avatarB.transform.position,
                speedA = speedA,
                speedB = speedB,
                centerDistanceM = postDist,
                minAllowedDistanceM = minAllowed,
                postResolveOverlapMm = postOverlapMm,
                bodyContactActive = bodyContact,
                boundaryClampActive = clampedA || clampedB,
                maxSolePenetrationMm = maxSolePen
            };
            return lastSample;
        }

        private static float ComputeHardStopDistance(float t, float vMax, float sprintDur, float brakeDur)
        {
            if (t <= sprintDur) return vMax * t;
            float bt = Mathf.Min(t - sprintDur, brakeDur);
            float decel = vMax / brakeDur;
            return vMax * sprintDur + vMax * bt - 0.5f * decel * bt * bt;
        }

        private static bool ClampToCourtAndBackstop(ref Vector3 pos, float radius)
        {
            bool clamped = false;
            float maxX = TrainingGymConfig.HalfWidth - radius;
            float minZ = TrainingGymConfig.NearBaselineZ + radius;
            float maxZ = TrainingGymConfig.FarBaselineZ - radius;

            if (pos.x < -maxX) { pos.x = -maxX; clamped = true; }
            else if (pos.x > maxX) { pos.x = maxX; clamped = true; }

            if (pos.z < minZ) { pos.z = minZ; clamped = true; }
            else if (pos.z > maxZ) { pos.z = maxZ; clamped = true; }

            // Backstop stanchion AABB vs circle push-out
            float closestX = Mathf.Clamp(pos.x, BackstopCenterXZ.x - BackstopHalfExtentsXZ.x, BackstopCenterXZ.x + BackstopHalfExtentsXZ.x);
            float closestZ = Mathf.Clamp(pos.z, BackstopCenterXZ.y - BackstopHalfExtentsXZ.y, BackstopCenterXZ.y + BackstopHalfExtentsXZ.y);
            float dx = pos.x - closestX;
            float dz = pos.z - closestZ;
            float d2 = dx * dx + dz * dz;
            if (d2 < radius * radius)
            {
                clamped = true;
                float d = Mathf.Sqrt(d2);
                if (d > 1e-4f)
                {
                    pos.x = closestX + (dx / d) * radius;
                    pos.z = closestZ + (dz / d) * radius;
                }
                else
                {
                    pos.z = BackstopCenterXZ.y + BackstopHalfExtentsXZ.y + radius;
                }
            }
            return clamped;
        }

        public void ApplyCamera()
        {
            if (labCamera == null || avatarA == null || avatarB == null) return;
            Vector3 mid = (avatarA.transform.position + avatarB.transform.position) * 0.5f;
            Vector3 target = mid + Vector3.up * 0.98f;

            switch (cameraAngleIndex)
            {
                case 0: // Front
                    labCamera.fieldOfView = 42f;
                    labCamera.transform.position = mid + new Vector3(0f, 1.15f, -3.85f);
                    break;
                case 1: // Side
                    labCamera.fieldOfView = 44f;
                    labCamera.transform.position = mid + new Vector3(4.1f, 1.08f, -0.15f);
                    break;
                default: // Match
                    labCamera.fieldOfView = 58f;
                    labCamera.transform.position = mid + new Vector3(0f, 2.95f, 4.25f);
                    break;
            }
            labCamera.transform.LookAt(target, Vector3.up);
        }

        private void OnGUI()
        {
            Rect safe = Screen.safeArea;
            float x = safe.x + 14f;
            float y = Screen.height - (safe.y + safe.height) + 14f;

            GUI.Box(new Rect(x, y, 390f, 136f), "AiBA CharacterLab (AVA-02 Dual Contact)");
            GUI.Label(new Rect(x + 12f, y + 26f, 366f, 22f),
                $"Drill: {activeDrill}  |  Dist: {lastSample.centerDistanceM:F2}m (Min {lastSample.minAllowedDistanceM:F2}m)");
            GUI.Label(new Rect(x + 12f, y + 48f, 366f, 22f),
                $"Overlap: {lastSample.postResolveOverlapMm:F2}mm | Contact: {lastSample.bodyContactActive} | Clamp: {lastSample.boundaryClampActive}");

            if (GUI.Button(new Rect(x + 12f, y + 78f, 114f, 28f), "Next Drill"))
            {
                SetDrill((CharacterContactDrill)(((int)activeDrill + 1) % 6));
            }
            if (GUI.Button(new Rect(x + 134f, y + 78f, 114f, 28f), "Switch Cam"))
            {
                cameraAngleIndex = (cameraAngleIndex + 1) % 3;
                ApplyCamera();
            }
        }
    }
}
