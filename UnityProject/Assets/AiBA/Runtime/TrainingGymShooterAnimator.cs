using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Bridges live RackRushScenePresenter state into AvatarShotMotionController so
    /// the shooter in TrainingGym animates smoothly through Catch -> Charge -> Release ->
    /// FollowThrough -> Land in sync with real shots without altering ball physics or HUD.
    /// </summary>
    [RequireComponent(typeof(AvatarShotMotionController))]
    public sealed class TrainingGymShooterAnimator : MonoBehaviour
    {
        [SerializeField] private RackRushScenePresenter presenter;

        private AvatarShotMotionController motion;
        private Vector3 anchorPos;
        private Quaternion anchorRot;
        private bool anchorCaptured;

        private long lastRunId;
        private int lastReleaseCount;
        private float postReleaseElapsed = 10f;
        private float chargeElapsed;

        private void Awake()
        {
            motion = GetComponent<AvatarShotMotionController>();
            if (presenter == null) presenter = FindFirstObjectByType<RackRushScenePresenter>();
        }

        private void LateUpdate() => UpdatePose(Time.deltaTime);

        public void UpdatePose(float elapsedSeconds)
        {
            if (motion == null) return;
            if (!anchorCaptured)
            {
                anchorPos = new Vector3(transform.position.x, 0f, transform.position.z);
                anchorRot = transform.rotation;
                anchorCaptured = true;
            }

            if (presenter == null || !presenter.HasSnapshot)
            {
                motion.EvaluatePhase(AvatarShotPhase.Catch, 0.5f, anchorPos, anchorRot, false);
                return;
            }

            if (presenter.ActiveRunId != lastRunId)
            {
                lastRunId = presenter.ActiveRunId;
                lastReleaseCount = 0;
                postReleaseElapsed = 10f;
                chargeElapsed = 0f;
            }

            if (presenter.BallReleasedTriggerCount > lastReleaseCount)
            {
                lastReleaseCount = presenter.BallReleasedTriggerCount;
                postReleaseElapsed = 0f;
                chargeElapsed = 0f;
            }

            float dt = presenter.CurrentSnapshot.paused ? 0f : elapsedSeconds;
            postReleaseElapsed += dt;

            RackRushPhase p = presenter.Phase;
            if (presenter.CurrentSnapshot.releasePending)
            {
                motion.EvaluatePhase(AvatarShotPhase.Release, 0.7f, anchorPos, anchorRot, false);
            }
            else if (p == RackRushPhase.Charging)
            {
                chargeElapsed = Mathf.Min(1f, chargeElapsed + dt * 1.45f);
                motion.EvaluatePhase(AvatarShotPhase.Charge, chargeElapsed, anchorPos, anchorRot, false);
            }
            else if (postReleaseElapsed < 0.25f)
            {
                motion.EvaluatePhase(AvatarShotPhase.FollowThrough, postReleaseElapsed / 0.25f, anchorPos, anchorRot, false);
            }
            else if (postReleaseElapsed < 0.58f)
            {
                motion.EvaluatePhase(AvatarShotPhase.Land, (postReleaseElapsed - 0.25f) / 0.33f, anchorPos, anchorRot, false);
            }
            else
            {
                chargeElapsed = 0f;
                motion.EvaluatePhase(AvatarShotPhase.Catch, 0.5f, anchorPos, anchorRot, false);
            }
        }
    }
}
