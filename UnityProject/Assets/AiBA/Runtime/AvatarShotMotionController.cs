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
    /// AVA-01 six-phase Mixamo skeleton shot &amp; backstep controller for both body types
    /// (star30 65-bone guard and nvidia23 35-bone forward).
    /// Poses hips, spine chain, head, clavicles, arms, wrists (gooseneck), legs, and flat-planted feet
    /// in character space so both Mixamo body types share authentic basketball jump-shot form
    /// with zero sole penetration and clean arm-torso clearance.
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

        // Smooth runtime pose blending (used by TrainingGymShooterAnimator)
        private readonly Dictionary<string, Quaternion> prevBlendedRot = new Dictionary<string, Quaternion>();
        private bool hasPrevBlendedPose;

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
            for (int i = 0; i < cachedSkins.Length; i++)
            {
                if (cachedSkins[i] != null)
                {
                    cachedSkins[i].updateWhenOffscreen = true;
                    cachedSkins[i].forceMatrixRecalculationPerRender = true;
                }
            }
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

        public void ResetPoseBlend()
        {
            prevBlendedRot.Clear();
            hasPrevBlendedPose = false;
        }

        public AvatarFrameTelemetry EvaluatePhase(
            AvatarShotPhase phase,
            float t,
            Vector3 anchorWorldPos,
            Quaternion anchorWorldRot,
            bool controlBallVisibility = true,
            float blendFactor = 1f)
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

            // Character local space: +Z forward (toward hoop), +Y up, +X right.
            // Flat-sole ankle-to-toe vector for Mixamo rigs (ankle is ~10cm above toe base).
            Vector3 flatRightFootDir = new Vector3(0.05f, -0.50f, 0.86f);
            Vector3 flatLeftFootDir = new Vector3(-0.05f, -0.50f, 0.86f);

            Vector3 spineDir = new Vector3(0f, 0.99f, 0.08f);
            Vector3 headDir = new Vector3(0f, 0.96f, 0.28f);
            Vector3 rClavDir = new Vector3(0.95f, 0.08f, 0.22f);
            Vector3 lClavDir = new Vector3(-0.95f, 0.08f, 0.22f);

            Vector3 rThighDir = new Vector3(0.08f, -0.95f, 0.25f);
            Vector3 rShinDir = new Vector3(0.05f, -0.98f, -0.14f);
            Vector3 lThighDir = new Vector3(-0.08f, -0.95f, 0.25f);
            Vector3 lShinDir = new Vector3(-0.05f, -0.98f, -0.14f);
            Vector3 rFootDir = flatRightFootDir;
            Vector3 lFootDir = flatLeftFootDir;

            Vector3 rUpperArmDir = new Vector3(0.26f, -0.55f, 0.79f);
            Vector3 rForeArmDir = new Vector3(-0.14f, 0.32f, 0.94f);
            Vector3 rHandDir = new Vector3(-0.08f, 0.55f, 0.83f);

            Vector3 lUpperArmDir = new Vector3(-0.26f, -0.55f, 0.79f);
            Vector3 lForeArmDir = new Vector3(0.16f, 0.30f, 0.94f);
            Vector3 lHandDir = new Vector3(0.10f, 0.45f, 0.88f);

            switch (phase)
            {
                case AvatarShotPhase.Catch:
                    // Balanced triple-threat pocket in front of right chest/hip, elbows clear of ribs
                    float breathe = Mathf.Sin(phaseProgress * Mathf.PI * 2f) * 0.015f;
                    spineDir = new Vector3(0f, 0.985f, 0.14f + breathe);
                    headDir = new Vector3(0f, 0.94f, 0.34f);
                    rClavDir = new Vector3(0.93f, 0.04f, 0.34f);
                    lClavDir = new Vector3(-0.93f, 0.04f, 0.34f);
                    rThighDir = new Vector3(0.10f, -0.92f, 0.34f);
                    rShinDir = new Vector3(0.06f, -0.96f, -0.22f);
                    lThighDir = new Vector3(-0.10f, -0.94f, 0.28f);
                    lShinDir = new Vector3(-0.06f, -0.97f, -0.18f);
                    rUpperArmDir = new Vector3(0.24f, -0.72f, 0.65f);
                    rForeArmDir = new Vector3(-0.14f, 0.12f, 0.98f);
                    rHandDir = new Vector3(-0.08f, 0.35f, 0.93f);
                    lUpperArmDir = new Vector3(-0.26f, -0.70f, 0.66f);
                    lForeArmDir = new Vector3(0.18f, 0.12f, 0.97f);
                    lHandDir = new Vector3(0.12f, 0.28f, 0.95f);
                    break;

                case AvatarShotPhase.Charge:
                    // Dip -> knee load -> smooth lift to right-brow set-point with cocked shooting wrist
                    float crouch = Mathf.Sin(Mathf.Min(1f, phaseProgress * 1.15f) * Mathf.PI * 0.82f);
                    float lift = Mathf.SmoothStep(0f, 1f, phaseProgress);
                    spineDir = new Vector3(0f, 0.98f, Mathf.Lerp(0.18f, 0.06f, lift));
                    headDir = new Vector3(0f, 0.95f, Mathf.Lerp(0.32f, 0.22f, lift));
                    rClavDir = Vector3.Lerp(new Vector3(0.92f, 0.06f, 0.36f), new Vector3(0.76f, 0.46f, 0.45f), lift);
                    lClavDir = Vector3.Lerp(new Vector3(-0.92f, 0.06f, 0.36f), new Vector3(-0.82f, 0.34f, 0.46f), lift);

                    rThighDir = new Vector3(0.10f, -0.82f - 0.12f * (1f - crouch), 0.54f * crouch + 0.18f);
                    rShinDir = new Vector3(0.06f, -0.92f, -0.34f * crouch - 0.08f);
                    lThighDir = new Vector3(-0.10f, -0.84f - 0.10f * (1f - crouch), 0.50f * crouch + 0.16f);
                    lShinDir = new Vector3(-0.06f, -0.93f, -0.30f * crouch - 0.08f);

                    // Classic 90-deg shooting elbow at brow height; guide hand cleanly beside ball
                    rUpperArmDir = Vector3.Lerp(new Vector3(0.24f, -0.32f, 0.91f), new Vector3(0.14f, 0.46f, 0.88f), lift);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.14f, 0.44f, 0.89f), new Vector3(-0.06f, 0.97f, 0.22f), lift);
                    rHandDir = Vector3.Lerp(new Vector3(-0.06f, 0.58f, 0.81f), new Vector3(-0.04f, 0.42f, -0.90f), lift);

                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.26f, -0.32f, 0.91f), new Vector3(-0.24f, 0.38f, 0.89f), lift);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.18f, 0.42f, 0.89f), new Vector3(0.18f, 0.88f, 0.44f), lift);
                    lHandDir = Vector3.Lerp(new Vector3(0.12f, 0.48f, 0.87f), new Vector3(0.14f, 0.78f, 0.61f), lift);
                    break;

                case AvatarShotPhase.Release:
                    // Explosive jump-shot extension: ~58-deg release arm angle + gooseneck wrist snap
                    float ext = Mathf.SmoothStep(0f, 1f, phaseProgress);
                    jumpY = Mathf.Lerp(0.14f, 0.31f, ext);
                    spineDir = new Vector3(0f, 0.995f, -0.05f * ext);
                    headDir = new Vector3(0f, 0.97f, 0.20f);
                    rClavDir = new Vector3(0.68f, 0.60f, 0.42f);
                    lClavDir = new Vector3(-0.84f, 0.32f, 0.42f);

                    // Athletic jump legs with subtle forward sweep & plantar-flexed toes
                    rThighDir = new Vector3(0.06f, -0.96f, 0.22f * ext + 0.08f);
                    rShinDir = new Vector3(0.05f, -0.98f, -0.10f);
                    lThighDir = new Vector3(-0.06f, -0.97f, 0.16f * ext + 0.06f);
                    lShinDir = new Vector3(-0.05f, -0.98f, -0.12f);
                    rFootDir = new Vector3(0.04f, -0.78f, 0.62f);
                    lFootDir = new Vector3(-0.04f, -0.78f, 0.62f);

                    rUpperArmDir = Vector3.Lerp(new Vector3(0.12f, 0.56f, 0.82f), new Vector3(0.06f, 0.84f, 0.54f), ext);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.06f, 0.96f, 0.26f), new Vector3(-0.03f, 0.84f, 0.54f), ext);
                    // Crisp downward gooseneck snap as ball leaves fingertips
                    rHandDir = Vector3.Lerp(new Vector3(-0.04f, 0.62f, 0.78f), new Vector3(-0.02f, -0.25f, 0.97f), ext);

                    // Guide hand stays cleanly at brow/cheek flank so single-hand shooting gooseneck pops
                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.26f, 0.24f, 0.93f), new Vector3(-0.32f, 0.30f, 0.90f), ext);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.16f, 0.68f, 0.72f), new Vector3(0.10f, 0.54f, 0.84f), ext);
                    lHandDir = new Vector3(0.06f, 0.48f, 0.87f);
                    ballHeld = phaseProgress < 0.75f;
                    break;

                case AvatarShotPhase.FollowThrough:
                    // Hold gooseneck high while descending smoothly from apex toward landing
                    float desc = phaseProgress * phaseProgress;
                    jumpY = Mathf.Lerp(0.31f, 0.03f, desc);
                    spineDir = new Vector3(0f, 0.995f, Mathf.Lerp(-0.05f, 0.04f, phaseProgress));
                    headDir = new Vector3(0f, 0.97f, 0.22f);
                    rClavDir = Vector3.Lerp(new Vector3(0.68f, 0.60f, 0.42f), new Vector3(0.74f, 0.48f, 0.46f), phaseProgress);
                    lClavDir = Vector3.Lerp(new Vector3(-0.84f, 0.32f, 0.42f), new Vector3(-0.92f, 0.08f, 0.36f), phaseProgress);

                    rThighDir = new Vector3(0.07f, -0.96f, Mathf.Lerp(0.26f, 0.16f, phaseProgress));
                    rShinDir = new Vector3(0.05f, -0.97f, -0.14f);
                    lThighDir = new Vector3(-0.07f, -0.96f, Mathf.Lerp(0.20f, 0.14f, phaseProgress));
                    lShinDir = new Vector3(-0.05f, -0.97f, -0.14f);
                    rFootDir = Vector3.Lerp(new Vector3(0.04f, -0.78f, 0.62f), flatRightFootDir, phaseProgress);
                    lFootDir = Vector3.Lerp(new Vector3(-0.04f, -0.78f, 0.62f), flatLeftFootDir, phaseProgress);

                    // Hold shooting arm gooseneck proudly, guide arm lowers naturally
                    rUpperArmDir = Vector3.Lerp(new Vector3(0.06f, 0.84f, 0.54f), new Vector3(0.10f, 0.74f, 0.66f), phaseProgress);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.03f, 0.84f, 0.54f), new Vector3(-0.03f, 0.72f, 0.69f), phaseProgress);
                    rHandDir = new Vector3(-0.02f, -0.32f, 0.95f);

                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.30f, 0.52f, 0.80f), new Vector3(-0.28f, -0.35f, 0.89f), phaseProgress);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.08f, 0.76f, 0.64f), new Vector3(0.08f, -0.10f, 0.99f), phaseProgress);
                    lHandDir = new Vector3(0.06f, -0.18f, 0.98f);
                    ballHeld = false;
                    break;

                case AvatarShotPhase.Land:
                    // Damped spring knee absorption + natural arm swing down to hip & back toward ready
                    float absorb = Mathf.Sin(phaseProgress * Mathf.PI) * Mathf.Exp(-0.6f * phaseProgress);
                    float armReturn = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, phaseProgress * 1.25f));
                    spineDir = new Vector3(0f, 0.975f, 0.18f * absorb + 0.08f);
                    headDir = new Vector3(0f, 0.95f, 0.30f);
                    rClavDir = Vector3.Lerp(new Vector3(0.78f, 0.38f, 0.46f), new Vector3(0.95f, 0.02f, 0.28f), armReturn);
                    lClavDir = new Vector3(-0.95f, 0.02f, 0.28f);

                    rThighDir = new Vector3(0.10f, -0.84f, 0.50f * absorb + 0.16f);
                    rShinDir = new Vector3(0.06f, -0.93f, -0.32f * absorb - 0.10f);
                    lThighDir = new Vector3(-0.10f, -0.84f, 0.50f * absorb + 0.16f);
                    lShinDir = new Vector3(-0.06f, -0.93f, -0.32f * absorb - 0.10f);

                    rUpperArmDir = Vector3.Lerp(new Vector3(0.18f, 0.20f, 0.96f), new Vector3(0.24f, -0.82f, 0.52f), armReturn);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.04f, 0.22f, 0.97f), new Vector3(-0.04f, -0.52f, 0.85f), armReturn);
                    rHandDir = Vector3.Lerp(new Vector3(-0.02f, -0.20f, 0.98f), new Vector3(-0.02f, -0.42f, 0.91f), armReturn);

                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.26f, -0.40f, 0.88f), new Vector3(-0.24f, -0.82f, 0.52f), armReturn);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.06f, -0.25f, 0.97f), new Vector3(0.04f, -0.52f, 0.85f), armReturn);
                    lHandDir = new Vector3(0.02f, -0.42f, 0.91f);
                    ballHeld = false;
                    break;

                case AvatarShotPhase.Backstep:
                    // Upright athletic backward stride with flat-planted stance foot
                    float cyc = phaseProgress * Mathf.PI * 2f;
                    float swing = Mathf.Sin(cyc);
                    backstepOffset = phaseProgress * 0.75f;
                    spineDir = new Vector3(0f, 0.985f, 0.12f);
                    headDir = new Vector3(0f, 0.95f, 0.30f);
                    rClavDir = new Vector3(0.95f, 0.02f, 0.26f);
                    lClavDir = new Vector3(-0.95f, 0.02f, 0.26f);

                    rThighDir = new Vector3(0.08f, -0.92f, 0.12f + 0.34f * swing);
                    rShinDir = new Vector3(0.06f, -0.95f, -0.14f - 0.24f * Mathf.Max(0f, -swing));
                    lThighDir = new Vector3(-0.08f, -0.92f, 0.12f - 0.34f * swing);
                    lShinDir = new Vector3(-0.06f, -0.95f, -0.14f - 0.24f * Mathf.Max(0f, swing));

                    rUpperArmDir = new Vector3(0.24f, -0.78f, 0.30f - 0.28f * swing);
                    rForeArmDir = new Vector3(-0.06f, -0.22f, 0.97f);
                    rHandDir = new Vector3(-0.04f, -0.18f, 0.98f);
                    lUpperArmDir = new Vector3(-0.24f, -0.78f, 0.30f + 0.28f * swing);
                    lForeArmDir = new Vector3(0.06f, -0.22f, 0.97f);
                    lHandDir = new Vector3(0.04f, -0.18f, 0.98f);
                    ballHeld = false;
                    break;
            }

            // Place root at anchor + jump/backstep offset first
            Vector3 backDir = -transform.forward;
            transform.position = anchorWorldPos + backDir * backstepOffset + Vector3.up * jumpY;

            // Spine chain + head (keep torso upright & eyes toward hoop)
            AimBone("Hips", "Spine", ToWorldDir(spineDir));
            AimBone("Spine", "Spine1", ToWorldDir(spineDir));
            AimBone("Spine1", "Spine2", ToWorldDir(spineDir));
            AimBone("Spine2", "Neck", ToWorldDir(spineDir));
            AimBone("Neck", "Head", ToWorldDir(headDir));

            // Clavicle elevation so overhead arm lift never pinches shoulders or clips chest
            AimBone("RightShoulder", "RightArm", ToWorldDir(rClavDir));
            AimBone("LeftShoulder", "LeftArm", ToWorldDir(lClavDir));

            // Legs & anatomically flat-planted (or airborne plantar-flexed) feet
            AimBone("RightUpLeg", "RightLeg", ToWorldDir(rThighDir));
            AimBone("RightLeg", "RightFoot", ToWorldDir(rShinDir));
            AimBone("LeftUpLeg", "LeftLeg", ToWorldDir(lThighDir));
            AimBone("LeftLeg", "LeftFoot", ToWorldDir(lShinDir));
            AimBone("RightFoot", "RightToeBase", ToWorldDir(rFootDir));
            AimBone("LeftFoot", "LeftToeBase", ToWorldDir(lFootDir));

            // Arms & wrists (shooting wrist cock + gooseneck snap)
            AimBone("RightArm", "RightForeArm", ToWorldDir(rUpperArmDir));
            AimBone("RightForeArm", "RightHand", ToWorldDir(rForeArmDir));
            AimHand("RightHand", "RightHandMiddle1", "RightHandIndex1", ToWorldDir(rHandDir));

            AimBone("LeftArm", "LeftForeArm", ToWorldDir(lUpperArmDir));
            AimBone("LeftForeArm", "LeftHand", ToWorldDir(lForeArmDir));
            AimHand("LeftHand", "LeftHandMiddle1", "LeftHandIndex1", ToWorldDir(lHandDir));

            // Optional smooth bone rotation blending for live gameplay transitions
            float clampedBlend = Mathf.Clamp01(blendFactor);
            if (clampedBlend < 0.999f && hasPrevBlendedPose)
            {
                foreach (var kv in bones)
                {
                    if (prevBlendedRot.TryGetValue(kv.Key, out Quaternion prevQ))
                    {
                        kv.Value.localRotation = Quaternion.Slerp(prevQ, kv.Value.localRotation, clampedBlend);
                    }
                }
            }
            foreach (var kv in bones)
            {
                prevBlendedRot[kv.Key] = kv.Value.localRotation;
            }
            hasPrevBlendedPose = true;

            // Ground soles flush to y = 0 during grounded phases (also forces Edit-mode skinning sync)
            bool grounded = phase != AvatarShotPhase.Release && phase != AvatarShotPhase.FollowThrough;
            if (grounded)
            {
                float minFootY = GetLowestFootSoleY();
                transform.position += new Vector3(0f, -minFootY, 0f);
            }
            else if (!Application.isPlaying)
            {
                // Flush skinned mesh matrix cache in Edit Mode so Metal captures show exact airborne pose
                FlushEditModeSkinning();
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

        private void AimHand(string handKey, string primaryFingerKey, string fallbackFingerKey, Vector3 desiredWorldDir)
        {
            Transform b = GetBone(handKey);
            Transform c = GetBone(primaryFingerKey) ?? GetBone(fallbackFingerKey);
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

            Transform rh = GetBone("RightHandMiddle1") ?? GetBone("RightHandIndex1") ?? GetBone("RightHand");
            Transform lh = GetBone("LeftHandMiddle1") ?? GetBone("LeftHandIndex1") ?? GetBone("LeftHand");
            float ballR = TrainingGymConfig.BallRadius;
            float offset = bodyProfile.handBallNormalOffsetMeters;

            if (rh != null && lh != null)
            {
                if (phase == AvatarShotPhase.Release)
                {
                    // Ball sits right off the shooting (right) hand fingertips above brow
                    Vector3 pushDir = (Vector3.up * 0.72f + transform.forward * 0.69f).normalized;
                    bodyProfile.heldBall.position = rh.position + pushDir * (ballR + offset);
                }
                else if (phase == AvatarShotPhase.Charge)
                {
                    // Set-point: cradled between shooting hand underneath and guide hand on left side
                    Vector3 mid = Vector3.Lerp(rh.position, lh.position, 0.38f);
                    Vector3 pushDir = (Vector3.up * 0.58f + transform.forward * 0.81f).normalized;
                    bodyProfile.heldBall.position = mid + pushDir * (ballR * 0.62f + offset);
                }
                else
                {
                    Vector3 mid = (rh.position + lh.position) * 0.5f;
                    Vector3 pushDir = (transform.forward * 0.78f + Vector3.up * 0.62f).normalized;
                    bodyProfile.heldBall.position = mid + pushDir * (ballR * 0.62f + offset);
                }
            }
        }

        private void FlushEditModeSkinning()
        {
            if (cachedSkins == null || bakedSoleMesh == null) return;
            for (int i = 0; i < cachedSkins.Length; i++)
            {
                var skin = cachedSkins[i];
                if (skin != null && skin.gameObject.activeInHierarchy)
                {
                    skin.BakeMesh(bakedSoleMesh);
                }
            }
        }

        private AvatarFrameTelemetry CollectTelemetry(AvatarShotPhase phase, float t, float jumpY, bool ballHeld)
        {
            Transform lt = GetBone("LeftToeBase") ?? GetBone("LeftFoot");
            Transform rt = GetBone("RightToeBase") ?? GetBone("RightFoot");
            Transform rh = GetBone("RightHandMiddle1") ?? GetBone("RightHandIndex1") ?? GetBone("RightHand");
            Transform lh = GetBone("LeftHandMiddle1") ?? GetBone("LeftHandIndex1") ?? GetBone("LeftHand");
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
                    Transform st = skin.transform;
                    float ls = Mathf.Abs(st.lossyScale.y);
                    if (ls > 5f || ls < 0.1f)
                    {
                        float by = skin.bounds.min.y;
                        if (by < minY) minY = by;
                        continue;
                    }
                    skin.BakeMesh(bakedSoleMesh);
                    bakedSoleMesh.GetVertices(bakedVerts);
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
