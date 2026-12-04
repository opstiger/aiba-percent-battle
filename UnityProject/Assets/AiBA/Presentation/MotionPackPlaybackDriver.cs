using AiBA.Bootstrap;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Live skeletal playback driver for the 7 imported Mixamo / T-stage JSON motion packs
    /// (common_run, common_backstep, pregame_dunk_aj, jean_tmac_shot, nvidia23_kb_shot, textmotion0_shot, dances).
    /// Blends smoothly onto the active shooter's Mixamo rig during celebrations, pregame warmups, and spot transitions
    /// without disturbing AvatarShotMotionController's 0.000m sole-grounded shot phases.
    /// </summary>
    public sealed class MotionPackPlaybackDriver : MonoBehaviour
    {
        private TrainingGymRackRushDriver liveDriver;
        private Transform cachedRigRoot;
        private MotionPackId activeClip = MotionPackId.Dances;
        private float clipElapsed;
        private float clipDuration;
        private float blendWeight;
        private bool isPlayingOverlay;
        private bool subscribed;

        public bool IsPlayingOverlay => isPlayingOverlay;
        public MotionPackId ActiveClip => activeClip;

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            TrySubscribe();
        }

        private void OnEnable() => TrySubscribe();

        private void OnDisable()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.NoticePublished -= HandleNotice;
                subscribed = false;
            }
        }

        private void TrySubscribe()
        {
            if (subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        public void PlayOverlay(MotionPackId id, float durationSeconds = 1.4f, float weight = 0.72f)
        {
            if (!MotionPackLibrary.TryLoad(id, out var clip) || !clip.HasSkeletalFrames) return;
            activeClip = id;
            clipElapsed = 0f;
            clipDuration = Mathf.Max(0.25f, durationSeconds > 0f ? durationSeconds : clip.DurationSeconds);
            blendWeight = Mathf.Clamp01(weight);
            isPlayingOverlay = true;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.ShotResolved && notice.made && liveDriver != null && liveDriver.HotHand.CurrentStreak >= 3)
            {
                // Hot Hand streak celebration overlay from frozen web dances.json
                PlayOverlay(MotionPackId.Dances, 1.35f, 0.45f);
            }
            else if (notice.kind == RackRushEvent.BallReleased)
            {
                isPlayingOverlay = false;
            }
        }

        private void LateUpdate()
        {
            if (!isPlayingOverlay) return;
            if (liveDriver != null && liveDriver.Session != null && liveDriver.Session.Current.phase == RackRushPhase.Charging)
            {
                isPlayingOverlay = false;
                return;
            }

            if (cachedRigRoot == null)
            {
                var shooter = GameObject.Find("TrainingGymShooterAvatar");
                if (shooter != null) cachedRigRoot = shooter.transform;
            }
            if (cachedRigRoot == null) return;

            clipElapsed += Time.deltaTime;
            if (clipElapsed >= clipDuration)
            {
                isPlayingOverlay = false;
                return;
            }

            float t01 = Mathf.Clamp01(clipElapsed / clipDuration);
            // Smooth ease-in / ease-out envelope so transitions back to shot pose are seamless
            float env = Mathf.Sin(t01 * Mathf.PI);
            MotionPackLibrary.ApplyPoseToRig(cachedRigRoot, activeClip, t01, blendWeight * env, loop: true);
        }
    }
}
