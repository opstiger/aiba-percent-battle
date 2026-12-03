using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum AvatarShotPhase
    {
        Catch = 0,
        Charge = 1,
        Release = 2,
        FollowThrough = 3,
        Land = 4,
        Backstep = 5
    }

    [Serializable]
    public struct AvatarFrameTelemetry
    {
        public string modelId;
        public string phase;
        public float phaseProgress;
        public float jumpHeightM;
        public float leftToeY;
        public float rightToeY;
        public float solePenetrationMm;
        public float rightHandToBallSurfaceMm;
        public float leftHandToBallSurfaceMm;
        public float armTorsoClearanceMm;
        public bool armCrossingTorso;
        public float stanceFootSlideMm;
        public bool ballHeld;
    }

    /// <summary>
    /// AVA-01 six-phase Mixamo skeleton shot & backstep controller for both body types
    /// (star30 65-bone guard and nvidia23 35-bone forward).
    /// Uses character-space AimBone (FromToRotation) so poses are 100% invariant to Mixamo
    /// local bone axis conventions and FBX default stride frames.
    /// </summary>
    public sealed class AvatarShotMotionController : MonoBehaviour
    {
        [SerializeField] private AvatarBodyProfile bodyProfile;
        [SerializeField] private AvatarShotPhase currentPhase = AvatarShotPhase.Catch;
        [SerializeField, Range(0f, 1f)] private float phaseProgress = 0.5f;

        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Quaternion> restLocalRot = new Dictionary<string, Quaternion>();
        private SkinnedMeshRenderer[] cachedSkins;
        private Mesh bakedSoleMesh;
        private readonly List<Vector3> bakedVerts = new List<Vector3>(4096);
        private bool initialized;

        private bool hasPrevStanceFoot;
        private Vector3 prevStanceFootWorld;
        private int prevStanceSide = -1;
        private float lastStanceSlideMm;

        public AvatarShotPhase CurrentPhase => currentPhase;
        public float PhaseProgress => phaseProgress;
        public int CachedBoneCount => bones.Count;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded()
        {
            if (initialized) return;
            if (bodyProfile == null) bodyProfile = GetComponent<AvatarBodyProfile>();
            if (bodyProfile != null) bodyProfile.CacheMixamoBones();

            bones.Clear();
            restLocalRot.Clear();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string key = NormalizeBoneName(t.name);
                if (!bones.ContainsKey(key))
                {
                    bones[key] = t;
                    restLocalRot[key] = t.localRotation;
                }
            }
            cachedSkins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (bakedSoleMesh == null) bakedSoleMesh = new Mesh();
            initialized = true;
        }

        private void OnDestroy()
        {
            if (bakedSoleMesh != null)
            {
                if (Application.isPlaying) Destroy(bakedSoleMesh);
                else DestroyImmediate(bakedSoleMesh);
                bakedSoleMesh = null;
            }
        }

        public void ResetBackstepTracker()
        {
            hasPrevStanceFoot = false;
            prevStanceSide = -1;
            lastStanceSlideMm = 0f;
        }

        public AvatarFrameTelemetry EvaluatePhase(AvatarShotPhase phase, float t, Vector3 anchorWorldPos, Quaternion anchorWorldRot, bool controlBallVisibility = true)
        {
            InitializeIfNeeded();
            currentPhase = phase;
            phaseProgress = Mathf.Clamp01(t);

            foreach (var kv in bones)
            {
                if (restLocalRot.TryGetValue(kv.Key, out Quaternion q))
                    kv.Value.localRotation = q;
            }

            transform.rotation = anchorWorldRot;
            float jumpY = 0f;
            float backstepOffset = 0f;
            bool ballHeld = true;

            // Default upright athletic directions in character local space (+Z forward, +Y up, +X right)
            Vector3 spineDir = new Vector3(0f, 0.99f, 0.08f);
            Vector3 rThighDir = new Vector3(0.06f, -0.96f, 0.22f);
            Vector3 rShinDir = new Vector3(0.04f, -0.98f, -0.14f);
            Vector3 lThighDir = new Vector3(-0.06f, -0.96f, 0.22f);
            Vector3 lShinDir = new Vector3(-0.04f, -0.98f, -0.14f);
            Vector3 rUpperArmDir = new Vector3(0.18f, -0.55f, 0.81f);
            Vector3 rForeArmDir = new Vector3(-0.18f, 0.25f, 0.95f);
            Vector3 lUpperArmDir = new Vector3(-0.18f, -0.55f, 0.81f);
            Vector3 lForeArmDir = new Vector3(0.18f, 0.25f, 0.95f);

            switch (phase)
            {
                case AvatarShotPhase.Catch:
                    // Athletic catch pocket in front of chest, both hands cradling ball
                    spineDir = new Vector3(0f, 0.98f, 0.14f);
                    rUpperArmDir = new Vector3(0.14f, -0.45f, 0.88f);
                    rForeArmDir = new Vector3(-0.20f, 0.28f, 0.94f);
                    lUpperArmDir = new Vector3(-0.14f, -0.45f, 0.88f);
                    lForeArmDir = new Vector3(0.20f, 0.28f, 0.94f);
                    break;

                case AvatarShotPhase.Charge:
                    // Athletic knee bend + raising ball to brow set-point
                    float crouch = Mathf.Sin(phaseProgress * Mathf.PI * 0.75f);
                    float lift = Mathf.SmoothStep(0f, 1f, phaseProgress);
                    spineDir = new Vector3(0f, 0.97f, 0.18f * (1f - lift * 0.5f));
                    rThighDir = new Vector3(0.08f, -0.82f - 0.12f * (1f - crouch), 0.52f * crouch + 0.15f);
                    rShinDir = new Vector3(0.05f, -0.94f, -0.30f * crouch);
                    lThighDir = new Vector3(-0.08f, -0.82f - 0.12f * (1f - crouch), 0.52f * crouch + 0.15f);
                    lShinDir = new Vector3(-0.05f, -0.94f, -0.30f * crouch);
                    rUpperArmDir = Vector3.Lerp(new Vector3(0.14f, -0.30f, 0.94f), new Vector3(0.12f, 0.58f, 0.80f), lift);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.16f, 0.48f, 0.86f), new Vector3(-0.12f, 0.92f, 0.36f), lift);
                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.14f, -0.30f, 0.94f), new Vector3(-0.16f, 0.52f, 0.84f), lift);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.16f, 0.48f, 0.86f), new Vector3(0.18f, 0.84f, 0.50f), lift);
                    break;

                case AvatarShotPhase.Release:
                    // High vertical jump shot release: straight legs, shooting arm extended high overhead
                    jumpY = Mathf.Lerp(0.16f, 0.32f, phaseProgress);
                    spineDir = new Vector3(0f, 0.99f, -0.04f);
                    rThighDir = new Vector3(0.05f, -0.99f, 0.06f);
                    rShinDir = new Vector3(0.04f, -0.99f, -0.06f);
                    lThighDir = new Vector3(-0.05f, -0.99f, 0.06f);
                    lShinDir = new Vector3(-0.04f, -0.99f, -0.06f);
                    rUpperArmDir = new Vector3(0.08f, 0.86f, 0.50f);
                    rForeArmDir = new Vector3(-0.06f, 0.92f, 0.38f);
                    lUpperArmDir = new Vector3(-0.14f, 0.72f, 0.68f);
                    lForeArmDir = new Vector3(0.14f, 0.78f, 0.60f);
                    ballHeld = phaseProgress < 0.75f;
                    break;

                case AvatarShotPhase.FollowThrough:
                    // Airborne gooseneck follow-through, ball already in flight
                    jumpY = Mathf.Lerp(0.30f, 0.05f, phaseProgress);
                    spineDir = new Vector3(0f, 0.99f, -0.03f);
                    rThighDir = new Vector3(0.05f, -0.99f, 0.08f);
                    rShinDir = new Vector3(0.04f, -0.99f, -0.08f);
                    lThighDir = new Vector3(-0.05f, -0.99f, 0.08f);
                    lShinDir = new Vector3(-0.04f, -0.99f, -0.08f);
                    rUpperArmDir = new Vector3(0.08f, 0.82f, 0.56f);
                    rForeArmDir = new Vector3(-0.04f, 0.80f, 0.59f);
                    lUpperArmDir = new Vector3(-0.18f, 0.40f - 0.35f * phaseProgress, 0.84f);
                    lForeArmDir = new Vector3(0.12f, 0.32f - 0.30f * phaseProgress, 0.90f);
                    ballHeld = false;
                    break;

                case AvatarShotPhase.Land:
                    // Grounded cushion flexion, arms swinging down smoothly
                    float absorb = Mathf.Sin(phaseProgress * Mathf.PI);
                    spineDir = new Vector3(0f, 0.97f, 0.16f * absorb + 0.05f);
                    rThighDir = new Vector3(0.08f, -0.84f, 0.48f * absorb + 0.12f);
                    rShinDir = new Vector3(0.05f, -0.94f, -0.28f * absorb);
                    lThighDir = new Vector3(-0.08f, -0.84f, 0.48f * absorb + 0.12f);
                    lShinDir = new Vector3(-0.05f, -0.94f, -0.28f * absorb);
                    rUpperArmDir = Vector3.Lerp(new Vector3(0.12f, 0.55f, 0.82f), new Vector3(0.18f, -0.85f, 0.45f), phaseProgress);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.06f, 0.62f, 0.78f), new Vector3(0.05f, -0.60f, 0.78f), phaseProgress);
                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.16f, 0.30f, 0.92f), new Vector3(-0.18f, -0.85f, 0.45f), phaseProgress);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.10f, 0.20f, 0.94f), new Vector3(-0.05f, -0.60f, 0.78f), phaseProgress);
                    ballHeld = false;
                    break;

                case AvatarShotPhase.Backstep:
                    // Upright athletic backward stride
                    float cyc = phaseProgress * Mathf.PI * 2f;
                    float swing = Mathf.Sin(cyc);
                    backstepOffset = phaseProgress * 0.75f;
                    spineDir = new Vector3(0f, 0.98f, 0.12f);
                    rThighDir = new Vector3(0.07f, -0.92f, 0.12f + 0.34f * swing);
                    rShinDir = new Vector3(0.05f, -0.95f, -0.12f - 0.25f * Mathf.Max(0f, -swing));
                    lThighDir = new Vector3(-0.07f, -0.92f, 0.12f - 0.34f * swing);
                    lShinDir = new Vector3(-0.05f, -0.95f, -0.12f - 0.25f * Mathf.Max(0f, swing));
                    rUpperArmDir = new Vector3(0.18f, -0.78f, 0.25f - 0.30f * swing);
                    rForeArmDir = new Vector3(-0.04f, -0.25f, 0.95f);
                    lUpperArmDir = new Vector3(-0.18f, -0.78f, 0.25f + 0.30f * swing);
                    lForeArmDir = new Vector3(0.04f, -0.25f, 0.95f);
                    ballHeld = false;
                    break;
            }

            // Place root at anchor + jump/backstep offset first
            Vector3 backDir = -transform.forward;
            transform.position = anchorWorldPos + backDir * backstepOffset + Vector3.up * jumpY;

            // Level hips upright (remove FBX mid-stride hip pitch/roll)
            AimBone("Hips", "Spine", ToWorldDir(spineDir));
            AimBone("Spine", "Spine2", ToWorldDir(spineDir));

            // Legs & flat-planted feet
            AimBone("RightUpLeg", "RightLeg", ToWorldDir(rThighDir));
            AimBone("RightLeg", "RightFoot", ToWorldDir(rShinDir));
            AimBone("LeftUpLeg", "LeftLeg", ToWorldDir(lThighDir));
            AimBone("LeftLeg", "LeftFoot", ToWorldDir(lShinDir));
            AimBone("RightFoot", "RightToeBase", ToWorldDir(new Vector3(0.04f, -0.08f, 0.99f)));
            AimBone("LeftFoot", "LeftToeBase", ToWorldDir(new Vector3(-0.04f, -0.08f, 0.99f)));

            // Arms
            AimBone("RightArm", "RightForeArm", ToWorldDir(rUpperArmDir));
            AimBone("RightForeArm", "RightHand", ToWorldDir(rForeArmDir));
            AimBone("LeftArm", "LeftForeArm", ToWorldDir(lUpperArmDir));
            AimBone("LeftForeArm", "LeftHand", ToWorldDir(lForeArmDir));

            // Ground soles flush to y = 0 during grounded phases
            bool grounded = phase != AvatarShotPhase.Release && phase != AvatarShotPhase.FollowThrough;
            if (grounded)
            {
                float minFootY = GetLowestFootSoleY();
                transform.position += new Vector3(0f, -minFootY, 0f);
            }

            // Position basketball cleanly in shooting pocket / release fingertips
            PositionHeldBall(ballHeld, phase, controlBallVisibility);

            return CollectTelemetry(phase, phaseProgress, jumpY, ballHeld);
        }

        private Vector3 ToWorldDir(Vector3 localDir)
        {
            return transform.TransformDirection(localDir.normalized);
        }

        private void AimBone(string boneKey, string childKey, Vector3 desiredWorldDir)
        {
            Transform b = GetBone(boneKey);
            Transform c = GetBone(childKey);
            if (b == null || c == null) return;
            Vector3 cur = c.position - b.position;
            if (cur.sqrMagnitude < 1e-6f) return;
            Quaternion delta = Quaternion.FromToRotation(cur.normalized, desiredWorldDir.normalized);
            b.rotation = delta * b.rotation;
        }

        private void PositionHeldBall(bool ballHeld, AvatarShotPhase phase, bool controlVisibility)
        {
            if (bodyProfile == null || bodyProfile.heldBall == null) return;
            if (controlVisibility) bodyProfile.heldBall.gameObject.SetActive(ballHeld);
            if (!ballHeld || !bodyProfile.heldBall.gameObject.activeSelf) return;

            Transform rh = GetBone("RightHandMiddle1") ?? GetBone("RightHand");
            Transform lh = GetBone("LeftHandMiddle1") ?? GetBone("LeftHand");
            float ballR = TrainingGymConfig.BallRadius;
            float offset = bodyProfile.handBallNormalOffsetMeters;

            if (rh != null && lh != null)
            {
                if (phase == AvatarShotPhase.Release)
                {
                    // Ball sits right off the shooting (right) hand fingertips above brow
                    Vector3 pushDir = (Vector3.up * 0.78f + transform.forward * 0.62f).normalized;
                    bodyProfile.heldBall.position = rh.position + pushDir * (ballR + offset);
                }
                else
                {
                    Vector3 mid = (rh.position + lh.position) * 0.5f;
                    Vector3 pushDir = (transform.forward * 0.75f + Vector3.up * 0.66f).normalized;
                    bodyProfile.heldBall.position = mid + pushDir * (ballR * 0.65f + offset);
                }
            }
        }

        private AvatarFrameTelemetry CollectTelemetry(AvatarShotPhase phase, float t, float jumpY, bool ballHeld)
        {
            Transform lt = GetBone("LeftToeBase") ?? GetBone("LeftFoot");
            Transform rt = GetBone("RightToeBase") ?? GetBone("RightFoot");
            Transform rh = GetBone("RightHandMiddle1") ?? GetBone("RightHand");
            Transform lh = GetBone("LeftHandMiddle1") ?? GetBone("LeftHand");
            Transform spine = GetBone("Spine1") ?? GetBone("Spine");
            Transform rFore = GetBone("RightForeArm");
            Transform lFore = GetBone("LeftForeArm");

            float leftToeY = lt != null ? lt.position.y : 0.02f;
            float rightToeY = rt != null ? rt.position.y : 0.02f;
            float soleMinY = GetLowestFootSoleY();
            float solePenMm = Mathf.Max(0f, -soleMinY * 1000f);

            float ballR = TrainingGymConfig.BallRadius;
            float rSurfaceMm = 0f;
            float lSurfaceMm = 0f;
            if (ballHeld && bodyProfile != null && bodyProfile.heldBall != null)
            {
                Vector3 bp = bodyProfile.heldBall.position;
                if (rh != null) rSurfaceMm = (Vector3.Distance(rh.position, bp) - ballR) * 1000f;
                if (lh != null) lSurfaceMm = (Vector3.Distance(lh.position, bp) - ballR) * 1000f;
            }

            float clearanceMm = 200f;
            bool crossing = false;
            if (spine != null)
            {
                Vector3 sp = spine.position;
                if (rFore != null)
                {
                    float dR = Vector2.Distance(new Vector2(rFore.position.x, rFore.position.z), new Vector2(sp.x, sp.z)) * 1000f;
                    clearanceMm = Mathf.Min(clearanceMm, dR);
                    Vector3 localR = transform.InverseTransformPoint(rFore.position);
                    if (localR.x < -0.06f) crossing = true;
                }
                if (lFore != null)
                {
                    float dL = Vector2.Distance(new Vector2(lFore.position.x, lFore.position.z), new Vector2(sp.x, sp.z)) * 1000f;
                    clearanceMm = Mathf.Min(clearanceMm, dL);
                    Vector3 localL = transform.InverseTransformPoint(lFore.position);
                    if (localL.x > 0.06f) crossing = true;
                }
            }

            if (phase == AvatarShotPhase.Backstep && lt != null && rt != null)
            {
                int stanceSide = leftToeY <= rightToeY ? 0 : 1;
                Vector3 stancePos = stanceSide == 0 ? lt.position : rt.position;
                if (hasPrevStanceFoot && stanceSide == prevStanceSide)
                {
                    Vector3 horizDelta = new Vector3(stancePos.x - prevStanceFootWorld.x, 0f, stancePos.z - prevStanceFootWorld.z);
                    transform.position -= horizDelta;
                    stancePos = stanceSide == 0 ? lt.position : rt.position;
                    lastStanceSlideMm = Vector2.Distance(
                        new Vector2(stancePos.x, stancePos.z),
                        new Vector2(prevStanceFootWorld.x, prevStanceFootWorld.z)
                    ) * 1000f;
                }
                else
                {
                    lastStanceSlideMm = 0f;
                }
                prevStanceFootWorld = stancePos;
                prevStanceSide = stanceSide;
                hasPrevStanceFoot = true;
            }
            else
            {
                ResetBackstepTracker();
            }

            return new AvatarFrameTelemetry
            {
                modelId = bodyProfile != null ? bodyProfile.modelId : name,
                phase = phase.ToString(),
                phaseProgress = t,
                jumpHeightM = jumpY,
                leftToeY = leftToeY,
                rightToeY = rightToeY,
                solePenetrationMm = solePenMm,
                rightHandToBallSurfaceMm = rSurfaceMm,
                leftHandToBallSurfaceMm = lSurfaceMm,
                armTorsoClearanceMm = clearanceMm,
                armCrossingTorso = crossing,
                stanceFootSlideMm = lastStanceSlideMm,
                ballHeld = ballHeld
            };
        }

        private float GetLowestFootSoleY()
        {
            // Exact skinned-vertex sole height (matches web hullMinY & Codex AvatarSoleContactCheck BakeMesh).
            if (cachedSkins != null && cachedSkins.Length > 0 && bakedSoleMesh != null)
            {
                float minY = float.PositiveInfinity;
                for (int i = 0; i < cachedSkins.Length; i++)
                {
                    var skin = cachedSkins[i];
                    if (skin == null || !skin.gameObject.activeInHierarchy) continue;
                    skin.BakeMesh(bakedSoleMesh);
                    bakedSoleMesh.GetVertices(bakedVerts);
                    Transform st = skin.transform;
                    for (int v = 0; v < bakedVerts.Count; v++)
                    {
                        float wy = st.TransformPoint(bakedVerts[v]).y;
                        if (wy < minY) minY = wy;
                    }
                }
                if (minY < float.PositiveInfinity) return minY;
            }
            return bodyProfile != null ? bodyProfile.ComputeRendererMinY() : transform.position.y;
        }

        private Transform GetBone(string key)
        {
            return bones.TryGetValue(key, out Transform t) ? t : null;
        }

        private static string NormalizeBoneName(string raw)
        {
            int idx = raw.IndexOf("mixamorig", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string tail = raw.Substring(idx + "mixamorig".Length).TrimStart(':', '_', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                if (!string.IsNullOrEmpty(tail)) return tail;
            }
            return raw;
        }
    }
}
