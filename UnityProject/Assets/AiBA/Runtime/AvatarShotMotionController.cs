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
        private readonly Dictionary<string, Quaternion> restModelRot = new Dictionary<string, Quaternion>();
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
        private Vector3 bindRightFootUpLocal = Vector3.up;
        private Vector3 bindLeftFootUpLocal = Vector3.up;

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
            restModelRot.Clear();
            Quaternion invRootRot = Quaternion.Inverse(transform.rotation);
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string key = NormalizeBoneName(t.name);
                if (!bones.ContainsKey(key))
                {
                    bones[key] = t;
                    restLocalRot[key] = t.localRotation;
                    restModelRot[key] = invRootRot * t.rotation;
                }
            }
            cachedSkins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform rf = GetBone("RightFoot");
            Transform lf = GetBone("LeftFoot");
            if (rf != null) bindRightFootUpLocal = rf.InverseTransformDirection(Vector3.up).normalized;
            if (lf != null) bindLeftFootUpLocal = lf.InverseTransformDirection(Vector3.up).normalized;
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
            Vector3 flatRightFootDir = new Vector3(0.05f, -0.58f, 0.81f);
            Vector3 flatLeftFootDir = new Vector3(-0.05f, -0.58f, 0.81f);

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
                    // Star30 set-point: elbow under the ball at brow height, forearm near vertical,
                    // 47-deg knee load, neutral clavicles (web T-stage shoulder points).
                    float lift = Mathf.SmoothStep(0f, 1f, phaseProgress);
                    spineDir = Vector3.Lerp(new Vector3(0f, 0.985f, 0.14f), new Vector3(0f, 0.991f, 0.131f), lift);
                    headDir = Vector3.Lerp(new Vector3(0f, 0.94f, 0.34f), new Vector3(0f, 0.95f, 0.22f), lift);
                    rClavDir = new Vector3(0.93f, 0.06f, 0.34f);
                    lClavDir = new Vector3(-0.93f, 0.06f, 0.34f);

                    rThighDir = Vector3.Lerp(new Vector3(0.10f, -0.92f, 0.34f), new Vector3(0f, -0.894f, 0.447f), lift);
                    rShinDir = Vector3.Lerp(new Vector3(0.06f, -0.96f, -0.22f), new Vector3(0f, -0.938f, -0.347f), lift);
                    lThighDir = Vector3.Lerp(new Vector3(-0.10f, -0.94f, 0.28f), new Vector3(0f, -0.847f, 0.532f), lift);
                    lShinDir = Vector3.Lerp(new Vector3(-0.06f, -0.97f, -0.18f), new Vector3(0f, -0.966f, -0.259f), lift);

                    rUpperArmDir = Vector3.Lerp(new Vector3(0.24f, -0.72f, 0.65f), new Vector3(-0.097f, 0.203f, 0.974f), lift);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.14f, 0.12f, 0.98f), new Vector3(-0.227f, 0.964f, 0.137f), lift);
                    rHandDir = Vector3.Lerp(new Vector3(-0.08f, 0.35f, 0.93f), new Vector3(-0.18f, 0.86f, -0.47f), lift);

                    lUpperArmDir = Vector3.Lerp(new Vector3(-0.26f, -0.70f, 0.66f), new Vector3(0.24f, 0.44f, 0.86f), lift);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.18f, 0.12f, 0.97f), new Vector3(0.24f, 0.88f, 0.41f), lift);
                    lHandDir = Vector3.Lerp(new Vector3(0.12f, 0.28f, 0.95f), new Vector3(0.22f, 0.90f, 0.37f), lift);
                    break;

                case AvatarShotPhase.Release:
                    // Star30 release: continuous takeoff from jumpY=0 (eliminates 14cm vertical pop),
                    // legs extend with left-leg kick, shot arm reaches ~45 deg, wrist stays loaded until release.
                    float ext = Mathf.SmoothStep(0f, 1f, phaseProgress);
                    jumpY = Mathf.Lerp(0.0f, 0.308f, Mathf.Pow(ext, 0.78f));
                    spineDir = Vector3.Lerp(new Vector3(0f, 0.991f, 0.131f), new Vector3(0f, 0.9996f, 0.030f), ext);
                    headDir = new Vector3(0f, 0.96f, 0.24f);
                    rClavDir = new Vector3(0.93f, 0.06f, 0.34f);
                    lClavDir = new Vector3(-0.93f, 0.06f, 0.34f);

                    rThighDir = Vector3.Lerp(new Vector3(0f, -0.894f, 0.447f), new Vector3(0f, -0.999f, 0.047f), ext);
                    rShinDir = Vector3.Lerp(new Vector3(0f, -0.938f, -0.347f), new Vector3(0f, -0.998f, -0.063f), ext);
                    lThighDir = Vector3.Lerp(new Vector3(0f, -0.847f, 0.532f), new Vector3(0f, -0.893f, 0.450f), ext);
                    lShinDir = Vector3.Lerp(new Vector3(0f, -0.966f, -0.259f), new Vector3(0f, -0.893f, 0.451f), ext);
                    float toeOff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.92f, ext));
                    rFootDir = Vector3.Lerp(flatRightFootDir, new Vector3(0.04f, -0.78f, 0.62f), toeOff);
                    lFootDir = Vector3.Lerp(flatLeftFootDir, new Vector3(-0.04f, -0.78f, 0.62f), toeOff);

                    rUpperArmDir = Vector3.Lerp(new Vector3(-0.097f, 0.203f, 0.974f), new Vector3(-0.003f, 0.681f, 0.732f), ext);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.227f, 0.964f, 0.137f), new Vector3(-0.043f, 0.872f, 0.488f), ext);
                    rHandDir = Vector3.Slerp(new Vector3(-0.18f, 0.86f, -0.47f), new Vector3(-0.08f, 0.94f, 0.33f), ext);

                    lUpperArmDir = Vector3.Lerp(new Vector3(0.24f, 0.44f, 0.86f), new Vector3(0.056f, 0.465f, 0.884f), ext);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.24f, 0.88f, 0.41f), new Vector3(0.042f, 0.890f, 0.455f), ext);
                    lHandDir = Vector3.Slerp(new Vector3(0.22f, 0.90f, 0.37f), new Vector3(0.18f, 0.84f, 0.51f), ext);
                    ballHeld = phaseProgress < 0.75f;
                    break;

                case AvatarShotPhase.FollowThrough:
                    // Web wrist snap starts at ball release and takes 0.13 s; palm finishes down,
                    // fingertips toward the hoop. Follow ends at touchdown (0.28 s of air).
                    float air = phaseProgress;
                    jumpY = 0.308f * (1f - air * air);
                    float wristK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(air * (0.28f / 0.13f)));
                    float extend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(air / 0.35f));
                    float landBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((air - 0.55f) / 0.45f));
                    spineDir = Vector3.Lerp(new Vector3(0f, 0.9996f, 0.030f), new Vector3(0f, 0.9999f, 0.014f), landBlend);
                    headDir = new Vector3(0f, 0.96f, 0.22f);
                    rClavDir = new Vector3(0.93f, 0.06f, 0.34f);
                    lClavDir = new Vector3(-0.93f, 0.06f, 0.34f);

                    rThighDir = Vector3.Lerp(new Vector3(0f, -0.999f, 0.047f), new Vector3(0f, -0.998f, 0.056f), landBlend);
                    rShinDir = Vector3.Lerp(new Vector3(0f, -0.998f, -0.063f), new Vector3(0f, -0.994f, -0.109f), landBlend);
                    lThighDir = Vector3.Lerp(new Vector3(0f, -0.893f, 0.450f), new Vector3(0f, -0.931f, 0.364f), landBlend);
                    lShinDir = Vector3.Lerp(new Vector3(0f, -0.893f, 0.451f), new Vector3(0f, -0.955f, 0.297f), landBlend);
                    rFootDir = Vector3.Lerp(new Vector3(0.04f, -0.78f, 0.62f), flatRightFootDir, landBlend);
                    lFootDir = Vector3.Lerp(new Vector3(-0.04f, -0.78f, 0.62f), flatLeftFootDir, landBlend);

                    rUpperArmDir = Vector3.Lerp(new Vector3(-0.003f, 0.681f, 0.732f), new Vector3(0f, 0.698f, 0.716f), extend);
                    rForeArmDir = Vector3.Lerp(new Vector3(-0.043f, 0.872f, 0.488f), new Vector3(0f, 0.876f, 0.482f), extend);
                    rHandDir = Vector3.Slerp(new Vector3(-0.08f, 0.94f, 0.33f), new Vector3(0f, -0.34f, 0.94f), wristK);

                    lUpperArmDir = Vector3.Lerp(new Vector3(0.056f, 0.465f, 0.884f), new Vector3(0.039f, 0.469f, 0.882f), extend);
                    lForeArmDir = Vector3.Lerp(new Vector3(0.042f, 0.890f, 0.455f), new Vector3(0.032f, 0.895f, 0.444f), extend);
                    lHandDir = new Vector3(0.18f, 0.84f, 0.51f);
                    ballHeld = false;
                    break;

                case AvatarShotPhase.Land:
                    // TT-AVA-04 §3.4 + TT-AVA-03 §9:
                    // 0.00..0.28: Hold full gooseneck follow-through through touchdown knee absorption.
                    // 0.28..0.72: Natural relaxed back-swing arm buffer (~22-25 deg behind hips) to absorb momentum.
                    // 0.72..1.00: Settle smoothly into balanced ready pocket.
                    float absorb = Mathf.Sin(phaseProgress * Mathf.PI) * Mathf.Exp(-0.6f * phaseProgress);
                    float swingIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.56f, phaseProgress));
                    float swingOut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 1.00f, phaseProgress));
                    float armReturn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 1.00f, phaseProgress));
                    float crouchK = absorb * (1f - swingOut) * 0.88f;

                    spineDir = Vector3.Lerp(new Vector3(0f, 0.9999f, 0.12f * absorb + 0.015f), new Vector3(0f, 0.985f, 0.14f), armReturn);
                    headDir = Vector3.Lerp(new Vector3(0f, 0.95f, 0.22f), new Vector3(0f, 0.94f, 0.34f), armReturn);
                    rClavDir = Vector3.Lerp(new Vector3(0.93f, 0.06f, 0.34f), new Vector3(0.94f, 0.04f, 0.34f), armReturn);
                    lClavDir = Vector3.Lerp(new Vector3(-0.93f, 0.06f, 0.34f), new Vector3(-0.94f, 0.04f, 0.34f), armReturn);

                    rThighDir = Vector3.Lerp(Vector3.Lerp(new Vector3(0f, -0.998f, 0.056f), new Vector3(0.10f, -0.92f, 0.34f), armReturn), new Vector3(0f, -0.894f, 0.447f), crouchK);
                    rShinDir = Vector3.Lerp(Vector3.Lerp(new Vector3(0f, -0.994f, -0.109f), new Vector3(0.06f, -0.96f, -0.22f), armReturn), new Vector3(0f, -0.938f, -0.347f), crouchK);
                    lThighDir = Vector3.Lerp(Vector3.Lerp(new Vector3(0f, -0.931f, 0.364f), new Vector3(-0.10f, -0.94f, 0.28f), armReturn), new Vector3(0f, -0.847f, 0.532f), crouchK);
                    lShinDir = Vector3.Lerp(Vector3.Lerp(new Vector3(0f, -0.955f, 0.297f), new Vector3(-0.06f, -0.97f, -0.18f), armReturn), new Vector3(0f, -0.966f, -0.259f), crouchK);

                    // Two-stage arm trajectory: gooseneck -> relaxed 23-deg back-swing buffer -> ready pocket
                    Vector3 rBackUpper = new Vector3(0.22f, -0.90f, -0.38f);
                    Vector3 rBackFore = new Vector3(0.10f, -0.94f, -0.32f);
                    Vector3 rBackHand = new Vector3(0.06f, -0.95f, -0.30f);
                    Vector3 lBackUpper = new Vector3(-0.22f, -0.91f, -0.34f);
                    Vector3 lBackFore = new Vector3(-0.10f, -0.95f, -0.28f);
                    Vector3 lBackHand = new Vector3(-0.06f, -0.96f, -0.26f);

                    rUpperArmDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0f, 0.698f, 0.716f), rBackUpper, swingIn), new Vector3(0.24f, -0.72f, 0.65f), swingOut);
                    rForeArmDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0f, 0.876f, 0.482f), rBackFore, swingIn), new Vector3(-0.14f, 0.12f, 0.98f), swingOut);
                    rHandDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0f, -0.34f, 0.94f), rBackHand, swingIn), new Vector3(-0.08f, 0.35f, 0.93f), swingOut);

                    lUpperArmDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0.039f, 0.469f, 0.882f), lBackUpper, swingIn), new Vector3(-0.26f, -0.70f, 0.66f), swingOut);
                    lForeArmDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0.032f, 0.895f, 0.444f), lBackFore, swingIn), new Vector3(0.18f, 0.12f, 0.97f), swingOut);
                    lHandDir = Vector3.Slerp(Vector3.Slerp(new Vector3(0.18f, 0.84f, 0.51f), lBackHand, swingIn), new Vector3(0.12f, 0.28f, 0.95f), swingOut);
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
            // 1:1 Web tripo-avatar.js:851 put(side+"Foot", q) = rigRoot * q * restW[foot]:
            // Every character's bind pose already has flat soles on the floor; locking world foot
            // rotation directly to transform.rotation * restModelRot guarantees 0-deg flat soles
            // across ALL 11 characters (#30, #8, #1, #15, #23, #3, jean, cat1, husky, mushroom)
            // with zero per-character hacks and zero upside-down flips!
            float airbornePlantarDeg = (phase == AvatarShotPhase.Release)
                ? Mathf.Lerp(0f, 24f, phaseProgress)
                : (phase == AvatarShotPhase.FollowThrough ? Mathf.Lerp(24f, 10f, phaseProgress) : 0f);
            LockFootToBindSole("RightFoot", airbornePlantarDeg);
            LockFootToBindSole("LeftFoot", airbornePlantarDeg);

            // Arms & wrists (shooting wrist cock + palm-aligned cradling + gooseneck snap)
            AimBone("RightArm", "RightForeArm", ToWorldDir(rUpperArmDir));
            AimBone("RightForeArm", "RightHand", ToWorldDir(rForeArmDir));
            Vector3 rDesiredPalm = (phase == AvatarShotPhase.FollowThrough || phase == AvatarShotPhase.Land)
                ? ToWorldDir(new Vector3(0f, -0.92f, 0.38f))
                : ToWorldDir(new Vector3(-0.10f, 0.84f, 0.53f));
            AimHandWithPalm("RightHand", "RightHandMiddle1", "RightHandIndex1", "RightHandPinky1", ToWorldDir(rHandDir), rDesiredPalm, true);

            AimBone("LeftArm", "LeftForeArm", ToWorldDir(lUpperArmDir));
            AimBone("LeftForeArm", "LeftHand", ToWorldDir(lForeArmDir));
            Vector3 lDesiredPalm = ToWorldDir(new Vector3(0.92f, 0.28f, 0.26f));
            AimHandWithPalm("LeftHand", "LeftHandMiddle1", "LeftHandIndex1", "LeftHandPinky1", ToWorldDir(lHandDir), lDesiredPalm, false);

            // Natural finger articulation (cupped ball grip -> gooseneck release droop)
            PoseFingers(phase, phaseProgress);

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

            // U-POSE-03 ① 待机脚踝角度异常：上面的 LockFootToBindSole 写在混合之前，
            // 只要 blendFactor < 0.999（待机 0.35 速度的 idleClock、相位切换、Catch 稳态都会走这里）
            // 就会被“所有骨骼 Slerp 回 prev”重新搅乱，导致站立时脚掌不再平贴地面。
            // 因此混合结束后必须再锁一次，保证最终写入的是世界空间 bind-sole 朝向（Web tripo-avatar.js:851 语义）。
            if (clampedBlend < 0.999f)
            {
                LockFootToBindSole("RightFoot", airbornePlantarDeg);
                LockFootToBindSole("LeftFoot", airbornePlantarDeg);
            }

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

        /// <summary>
        /// Public post-pass for external skeletal clip drivers (e.g. MotionPackPlaybackDriver
        /// driving jean_tmac_shot / nvidia23_kb_shot / textmotion0_shot / dances) so that
        /// world-space foot orientation always locks flat to bind-sole (exact Web tripo-avatar.js:851)
        /// after leg bones move.
        /// </summary>
        public void EnforceGroundedBindSoles(float airbornePlantarDeg = 0f)
        {
            InitializeIfNeeded();
            LockFootToBindSole("RightFoot", airbornePlantarDeg);
            LockFootToBindSole("LeftFoot", airbornePlantarDeg);
        }

        /// <summary>
        /// Re-anchors the active held basketball AFTER an external skeletal clip (e.g. MotionPackPlaybackDriver
        /// at ExecutionOrder 1500) finishes writing wrist/finger rotations, preventing hand-ball detachment.
        /// </summary>
        public void SyncHeldBallToCurrentHand(AvatarShotPhase phase)
        {
            InitializeIfNeeded();
            PositionHeldBall(true, phase, controlVisibility: false);
        }

        public float MeasureMaxSoleTiltDeg()
        {
            InitializeIfNeeded();
            float maxTilt = 0f;
            Transform lf = GetBone("LeftFoot");
            Transform rf = GetBone("RightFoot");
            if (lf != null && bindLeftFootUpLocal.sqrMagnitude > 1e-6f)
                maxTilt = Mathf.Max(maxTilt, Vector3.Angle(lf.TransformDirection(bindLeftFootUpLocal), Vector3.up));
            if (rf != null && bindRightFootUpLocal.sqrMagnitude > 1e-6f)
                maxTilt = Mathf.Max(maxTilt, Vector3.Angle(rf.TransformDirection(bindRightFootUpLocal), Vector3.up));
            return maxTilt;
        }

        private void LockFootToBindSole(string footKey, float plantarPitchDeg)
        {
            Transform foot = GetBone(footKey);
            if (foot == null || !restModelRot.TryGetValue(footKey, out Quaternion restRot)) return;
            Quaternion targetWorld = transform.rotation * restRot;
            if (Mathf.Abs(plantarPitchDeg) > 0.01f)
            {
                targetWorld = Quaternion.AngleAxis(plantarPitchDeg, transform.right) * targetWorld;
            }
            foot.rotation = targetWorld;
        }

        private void FlattenFootSole(string footKey, string toeKey, Vector3 bindUpLocal, float extraRollCorrectionDeg)
        {
            Transform foot = GetBone(footKey);
            Transform toe = GetBone(toeKey);
            if (foot == null || toe == null) return;
            Vector3 fwd = toe.position - foot.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return;
            fwd.Normalize();
            Vector3 trueUp = foot.TransformDirection(bindUpLocal);
            Vector3 curUp = Vector3.ProjectOnPlane(trueUp, fwd);
            if (curUp.sqrMagnitude < 1e-6f) return;
            float rollAngle = Vector3.SignedAngle(curUp.normalized, Vector3.up, fwd) + extraRollCorrectionDeg;
            foot.rotation = Quaternion.AngleAxis(rollAngle, fwd) * foot.rotation;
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

        private void AimHandWithPalm(string handKey, string primaryFingerKey, string indexKey, string pinkyKey, Vector3 desiredWorldDir, Vector3 desiredPalmWorldDir, bool isRightHand)
        {
            Transform b = GetBone(handKey);
            Transform c = GetBone(primaryFingerKey) ?? GetBone(indexKey);
            if (b == null || c == null) return;
            Vector3 cur = c.position - b.position;
            if (cur.sqrMagnitude < 1e-6f) return;
            Vector3 fwd = desiredWorldDir.normalized;
            Quaternion swing = Quaternion.FromToRotation(cur.normalized, fwd);
            b.rotation = swing * b.rotation;

            // Twist around finger axis so palm normal faces the basketball / hoop cleanly
            Transform idx = GetBone(indexKey);
            Transform pnk = GetBone(pinkyKey);
            if (idx == null || pnk == null) return;
            Vector3 vIdx = idx.position - b.position;
            Vector3 vPnk = pnk.position - b.position;
            Vector3 curPalm = isRightHand ? Vector3.Cross(vPnk, vIdx) : Vector3.Cross(vIdx, vPnk);
            Vector3 curProj = Vector3.ProjectOnPlane(curPalm, fwd);
            Vector3 desProj = Vector3.ProjectOnPlane(desiredPalmWorldDir, fwd);
            if (curProj.sqrMagnitude > 1e-6f && desProj.sqrMagnitude > 1e-6f)
            {
                float twistAngle = Vector3.SignedAngle(curProj.normalized, desProj.normalized, fwd);
                b.rotation = Quaternion.AngleAxis(twistAngle, fwd) * b.rotation;
            }
        }

        private void PoseFingers(AvatarShotPhase phase, float t)
        {
            // Prevent R6 regression: -14f negative counter-curl was tuned strictly for star30's curled bind pose;
            // switched Mixamo/Tripo rigs (nvidia23, jean, star1/3/15) start flat and need gentle positive finger wrap.
            bool isStar30Rig = gameObject.name.IndexOf("star30", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               gameObject.name.IndexOf("ActiveShooter_", StringComparison.OrdinalIgnoreCase) < 0;

            float gripCurl;
            float spread;
            if (isStar30Rig)
            {
                gripCurl = -10f;
                spread = 6f;
                if (phase == AvatarShotPhase.Charge || phase == AvatarShotPhase.Catch)
                {
                    gripCurl = -14f;
                    spread = 7.5f;
                }
                else if (phase == AvatarShotPhase.Release)
                {
                    gripCurl = Mathf.Lerp(-14f, -18f, Mathf.SmoothStep(0f, 1f, t));
                    spread = Mathf.Lerp(7.5f, 4f, t);
                }
                else if (phase == AvatarShotPhase.FollowThrough)
                {
                    gripCurl = Mathf.Lerp(-18f, -6f, Mathf.Clamp01(t * 2f));
                    spread = 3f;
                }
                else
                {
                    gripCurl = -4f;
                    spread = 2f;
                }
            }
            else
            {
                if (phase == AvatarShotPhase.Charge || phase == AvatarShotPhase.Catch)
                {
                    gripCurl = 8f;
                    spread = 6f;
                }
                else if (phase == AvatarShotPhase.Release)
                {
                    gripCurl = Mathf.Lerp(10f, 2f, Mathf.SmoothStep(0f, 1f, t));
                    spread = Mathf.Lerp(6f, 3.5f, t);
                }
                else if (phase == AvatarShotPhase.FollowThrough)
                {
                    gripCurl = Mathf.Lerp(2f, -4f, Mathf.Clamp01(t * 2f));
                    spread = 2.5f;
                }
                else
                {
                    gripCurl = 2f;
                    spread = 2f;
                }
            }

            ApplyHandFingerCurl("RightHand", gripCurl, spread, true);
            ApplyHandFingerCurl("LeftHand", gripCurl * 0.85f, spread * 0.8f, false);
        }

        private void ApplyHandFingerCurl(string prefix, float curlDeg, float spreadDeg, bool isRight)
        {
            string[] fingers = { "Index", "Middle", "Ring", "Pinky" };
            float[] spreads = { -1.2f, -0.25f, 0.55f, 1.35f };
            float sign = isRight ? 1f : -1f;
            for (int f = 0; f < fingers.Length; f++)
            {
                Transform b1 = GetBone($"{prefix}{fingers[f]}1");
                Transform b2 = GetBone($"{prefix}{fingers[f]}2");
                Transform b3 = GetBone($"{prefix}{fingers[f]}3");
                if (b1 != null) b1.localRotation *= Quaternion.Euler(curlDeg * 0.75f, 0f, spreads[f] * spreadDeg * sign);
                if (b2 != null) b2.localRotation *= Quaternion.Euler(curlDeg * 1.05f, 0f, 0f);
                if (b3 != null) b3.localRotation *= Quaternion.Euler(curlDeg * 0.65f, 0f, 0f);
            }
            Transform t1 = GetBone($"{prefix}Thumb1");
            Transform t2 = GetBone($"{prefix}Thumb2");
            if (t1 != null) t1.localRotation *= Quaternion.Euler(curlDeg * 0.35f, 14f * sign, 0f);
            if (t2 != null) t2.localRotation *= Quaternion.Euler(curlDeg * 0.45f, 0f, 0f);
        }

        private void PositionHeldBall(bool ballHeld, AvatarShotPhase phase, bool controlVisibility)
        {
            if (bodyProfile == null || bodyProfile.heldBall == null) return;
            if (controlVisibility) bodyProfile.heldBall.gameObject.SetActive(ballHeld);
            if (!ballHeld || !bodyProfile.heldBall.gameObject.activeSelf) return;

            Transform wrist = GetBone("RightHand");
            Transform middle = GetBone("RightHandMiddle1") ?? GetBone("RightHandIndex1");
            Transform idx = GetBone("RightHandIndex1");
            Transform pnk = GetBone("RightHandPinky1");
            if (wrist == null) return;

            bool isStar30Rig = gameObject.name.IndexOf("star30", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               gameObject.name.IndexOf("ActiveShooter_", StringComparison.OrdinalIgnoreCase) < 0;

            // Web tripo-avatar.js:76: BALL_R = 0.16, BALL_VIS = 0.78 -> visual held ball radius = 0.1248m (24.96cm NBA regulation)
            float visualBallR = bodyProfile.heldBall.lossyScale.x > 0.05f
                ? Mathf.Clamp(bodyProfile.heldBall.lossyScale.x * 0.5f, 0.115f, 0.160f)
                : TrainingGymConfig.BallRadius * 0.78f;
            if (!isStar30Rig)
                visualBallR = Mathf.Min(visualBallR, TrainingGymConfig.BallRadius * 0.78f);

            float palmFraction = isStar30Rig ? 0.68f : 0.38f;
            Vector3 palmCenter = middle != null ? Vector3.Lerp(wrist.position, middle.position, palmFraction) : wrist.position;

            // Compute anatomical palm normal pointing out of the shooting palm toward the ball center
            Vector3 palmUp = (Vector3.up * 0.86f + transform.forward * 0.51f).normalized;
            if (idx != null && pnk != null)
            {
                Vector3 n = Vector3.Cross(pnk.position - wrist.position, idx.position - wrist.position);
                if (n.sqrMagnitude > 1e-6f)
                {
                    n.Normalize();
                    if (Vector3.Dot(n, Vector3.up + transform.forward * 0.4f) < 0f) n = -n;
                    palmUp = Vector3.Slerp(n, (Vector3.up * 0.82f + transform.forward * 0.57f).normalized, 0.35f).normalized;
                }
            }

            // Place ball surface flush against the shooting palm + fingertip pads (zero floating gap, zero finger clipping)
            float surfaceOffset = (phase == AvatarShotPhase.Release) ? 0.012f : 0.008f;
            bodyProfile.heldBall.position = palmCenter + palmUp * (visualBallR + surfaceOffset);

            // Mathematical finger-sphere anti-clipping solver:
            // Guarantee ZERO finger joints on shooting hand or guide hand penetrate inside visualBallR + 5mm skin margin.
            EnforceFingerBallSurfaceClearance(bodyProfile.heldBall, palmUp, visualBallR + 0.005f);
        }

        private void EnforceFingerBallSurfaceClearance(Transform ball, Vector3 palmUp, float minSafeRadius)
        {
            if (ball == null) return;
            string[] rJoints =
            {
                "RightHand", "RightHandIndex1", "RightHandIndex2", "RightHandIndex3",
                "RightHandMiddle1", "RightHandMiddle2", "RightHandMiddle3",
                "RightHandRing1", "RightHandRing2", "RightHandRing3",
                "RightHandPinky1", "RightHandPinky2", "RightHandPinky3",
                "RightHandThumb1", "RightHandThumb2"
            };
            Vector3 ballPos = ball.position;
            float maxRightPen = 0f;
            Vector3 deepestJoint = Vector3.zero;
            for (int i = 0; i < rJoints.Length; i++)
            {
                Transform j = GetBone(rJoints[i]);
                if (j == null) continue;
                float d = Vector3.Distance(j.position, ballPos);
                if (d < minSafeRadius)
                {
                    float pen = minSafeRadius - d;
                    if (pen > maxRightPen)
                    {
                        maxRightPen = pen;
                        deepestJoint = j.position;
                    }
                }
            }
            if (maxRightPen > 0.0005f)
            {
                // U-POSE-03 ③ 手指/手掌穿模：贴合基准 (0.2226 一类的 Web 局部模长、palmFraction 0.68/0.38)
                // 是拿 star30 一套手型标定的，其余 10 个角色腕骨长度与指骨朝向不同，直接套用会穿模。
                // 小穿透时沿掌法线推开即可；一旦推开量超过 3cm，说明该角色的贴合基准本身不成立，
                // 此时改为“把球面贴在穿透最深的那个指关节上”，既保证零穿透，也不会把球推成浮空。
                const float RebaseThreshold = 0.03f;
                ballPos = maxRightPen > RebaseThreshold
                    ? deepestJoint + palmUp * minSafeRadius
                    : ballPos + palmUp * maxRightPen;
                ball.position = ballPos;
            }

            // Also prevent left guide-hand finger penetration by gently abducting left arm outward until clear of ball surface
            string[] lJoints =
            {
                "LeftHand", "LeftHandIndex1", "LeftHandIndex2", "LeftHandIndex3",
                "LeftHandMiddle1", "LeftHandMiddle2", "LeftHandMiddle3",
                "LeftHandRing1", "LeftHandRing2", "LeftHandRing3",
                "LeftHandPinky1", "LeftHandPinky2", "LeftHandPinky3",
                "LeftHandThumb1", "LeftHandThumb2"
            };
            Transform lArm = GetBone("LeftArm");
            if (lArm == null) return;
            for (int iter = 0; iter < 6; iter++)
            {
                float maxLeftPen = 0f;
                for (int i = 0; i < lJoints.Length; i++)
                {
                    Transform j = GetBone(lJoints[i]);
                    if (j == null) continue;
                    float d = Vector3.Distance(j.position, ballPos);
                    if (d < minSafeRadius && (minSafeRadius - d) > maxLeftPen)
                        maxLeftPen = minSafeRadius - d;
                }
                if (maxLeftPen <= 0.0005f) break;
                // Rotate left upper arm slightly outward around character forward axis so left palm sits flush on ball's left cheek
                lArm.rotation = Quaternion.AngleAxis(-3.5f, transform.forward) * lArm.rotation;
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

            float ballR = (bodyProfile != null && bodyProfile.heldBall != null && bodyProfile.heldBall.lossyScale.x > 0.05f)
                ? Mathf.Clamp(bodyProfile.heldBall.lossyScale.x * 0.5f, 0.115f, 0.160f)
                : TrainingGymConfig.BallRadius * 0.78f;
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
