using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Bridges live RackRushScenePresenter state into AvatarShotMotionController so
    /// the shooter in TrainingGym animates smoothly through Catch -> Charge -> Release ->
    /// FollowThrough -> Land with continuous bone slerp blending (no phase pops).
    /// </summary>
    [DefaultExecutionOrder(1400)]
    [RequireComponent(typeof(AvatarShotMotionController))]
    public sealed class TrainingGymShooterAnimator : MonoBehaviour
    {
        [SerializeField] private RackRushScenePresenter presenter;

        public AvatarShotPhase CurrentPhase { get; private set; } = AvatarShotPhase.Catch;

        private AvatarShotMotionController motion;
        private Vector3 anchorPos;
        private Quaternion anchorRot;
        private bool anchorCaptured;

        private long lastRunId;
        private int lastReleaseCount;
        private float postReleaseElapsed = 10f;
        private float releasePendingElapsed;
        private float chargeElapsed;
        private float idleClock;

        private void Awake()
        {
            motion = GetComponent<AvatarShotMotionController>();
            if (presenter == null) presenter = FindFirstObjectByType<RackRushScenePresenter>();
        }

        private void LateUpdate() => UpdatePose(Time.deltaTime);

        public void UpdatePose(float elapsedSeconds)
        {
            if (motion == null) return;
            if (!anchorCaptured || Mathf.Abs(transform.position.x - anchorPos.x) > 0.05f || Mathf.Abs(transform.position.z - anchorPos.z) > 0.05f)
            {
                anchorPos = new Vector3(transform.position.x, 0f, transform.position.z);
                anchorRot = transform.rotation;
                anchorCaptured = true;
            }

            float rawDt = Mathf.Max(0f, elapsedSeconds);
            if (presenter == null || !presenter.HasSnapshot)
            {
                CurrentPhase = AvatarShotPhase.Catch;
                idleClock = (idleClock + rawDt * 0.35f) % 1f;
                motion.EvaluatePhase(AvatarShotPhase.Catch, idleClock, anchorPos, anchorRot, false, 1f);
                return;
            }

            if (presenter.ActiveRunId != lastRunId)
            {
                lastRunId = presenter.ActiveRunId;
                lastReleaseCount = 0;
                postReleaseElapsed = 10f;
                releasePendingElapsed = 0f;
                chargeElapsed = 0f;
                motion.ResetPoseBlend();
            }

            if (presenter.BallReleasedTriggerCount > lastReleaseCount)
            {
                lastReleaseCount = presenter.BallReleasedTriggerCount;
                postReleaseElapsed = 0f;
                releasePendingElapsed = 0f;
                chargeElapsed = 0f;
            }

            float dt = presenter.CurrentSnapshot.paused ? 0f : rawDt;
            postReleaseElapsed += dt;
            idleClock = (idleClock + dt * 0.35f) % 1f;

            // Smooth exponential slerp rate so phase transitions never snap
            float blend = dt > 0f ? 1f - Mathf.Exp(-18f * dt) : 1f;

            RackRushPhase p = presenter.Phase;
            if (presenter.CurrentSnapshot.releasePending)
            {
                CurrentPhase = AvatarShotPhase.Release;
                releasePendingElapsed += dt;
                float relT = Mathf.Clamp01(releasePendingElapsed / 0.11f);
                motion.EvaluatePhase(AvatarShotPhase.Release, relT, anchorPos, anchorRot, false, Mathf.Max(blend, 0.45f));
            }
            else if (p == RackRushPhase.Charging)
            {
                CurrentPhase = AvatarShotPhase.Charge;
                releasePendingElapsed = 0f;
                chargeElapsed = Mathf.Min(1f, chargeElapsed + dt * 1.45f);
                motion.EvaluatePhase(AvatarShotPhase.Charge, chargeElapsed, anchorPos, anchorRot, false, blend);
            }
            else if (postReleaseElapsed < 0.28f)
            {
                CurrentPhase = AvatarShotPhase.FollowThrough;
                releasePendingElapsed = 0f;
                motion.EvaluatePhase(AvatarShotPhase.FollowThrough, postReleaseElapsed / 0.28f, anchorPos, anchorRot, false, blend);
            }
            else if (postReleaseElapsed < 0.68f)
            {
                CurrentPhase = AvatarShotPhase.Land;
                releasePendingElapsed = 0f;
                motion.EvaluatePhase(AvatarShotPhase.Land, (postReleaseElapsed - 0.28f) / 0.40f, anchorPos, anchorRot, false, blend);
            }
            else
            {
                CurrentPhase = AvatarShotPhase.Catch;
                releasePendingElapsed = 0f;
                chargeElapsed = 0f;
                motion.EvaluatePhase(AvatarShotPhase.Catch, idleClock, anchorPos, anchorRot, false, blend);
            }
        }
    }
}
