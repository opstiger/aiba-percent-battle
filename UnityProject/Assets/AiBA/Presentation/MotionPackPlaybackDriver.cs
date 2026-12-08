using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Live skeletal playback driver for the 7 imported Mixamo / T-stage JSON motion packs
    /// (common_run, common_backstep, pregame_dunk_aj, jean_tmac_shot, nvidia23_kb_shot, textmotion0_shot, dances).
    /// Blends smoothly onto the active shooter's Mixamo rig during celebrations, pregame warmups, and spot transitions,
    /// and drives the per-player shot clips in live shooting (jean -> jean_tmac_shot, nvidia23 -> nvidia23_kb_shot,
    /// star1/star3/star15 -> textmotion0_shot). star30 keeps the procedural AvatarShotMotionController.
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class MotionPackPlaybackDriver : MonoBehaviour
    {
        private const float TicksPerSecond = 60f;
        private static readonly string[] ShotArmBones =
        {
            "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
            "RightShoulder", "RightArm", "RightForeArm", "RightHand"
        };

        // 1:1 Web tripo-avatar.js:851 — never let raw JSON clip foot/toe euler flips override
        // flat bind-sole foot orientation on jean (#8), nvidia23 (#23), star1 (#1), star3, star15.
        private static readonly string[] ExcludedFootBones =
        {
            "LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"
        };

        private TrainingGymRackRushDriver liveDriver;
        private RackRushScenePresenter presenter;
        private PlayerRosterSwitcher roster;
        private Transform overlayRig;
        private Transform[] overlayBones;
        private Quaternion[] overlayBindRotations;
        private MotionPackId boundOverlayClip;
        private MotionPackId activeClip = MotionPackId.Dances;
        private float clipElapsed;
        private float clipDuration;
        private float blendWeight;
        private bool isPlayingOverlay;
        private bool forcePregameOverlay;
        private bool subscribed;

        private bool hasShotClip;
        private MotionPackId shotClipId;
        private MotionClipAsset shotClip;
        private string shotPlayerId;
        private Transform cachedShotRig;
        private Transform[] shotBones;
        private Quaternion[] shotBindRotations;
        private bool[] shotDriveMask;
        private float shotWeight;
        private float shotFrame;
        private float chargeFrame;
        private bool chargeFrameValid;
        private float pendingTicks;
        private int releaseTick = -1;
        private int lastReleaseCount;
        private int lastTick;
        private long shotRunId = -1;
        private bool useBaseJumpShot;

        public bool IsPlayingOverlay => isPlayingOverlay;
        public MotionPackId ActiveClip => activeClip;
        public bool IsDrivingShotClip { get; private set; }
        public string ShotClipPlayerId => shotPlayerId;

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

        public void PlayOverlay(MotionPackId id, float durationSeconds = 1.4f, float weight = 0.72f, bool forceDuringPregame = false)
        {
            if (!MotionPackLibrary.TryLoad(id, out var clip) || !clip.HasSkeletalFrames) return;
            activeClip = id;
            clipElapsed = 0f;
            clipDuration = Mathf.Max(0.25f, durationSeconds > 0f ? durationSeconds : clip.DurationSeconds);
            blendWeight = Mathf.Clamp01(weight);
            forcePregameOverlay = forceDuringPregame;
            isPlayingOverlay = true;
        }

        public void StopOverlay()
        {
            isPlayingOverlay = false;
            forcePregameOverlay = false;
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
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (UpdateShotClip()) return;
            UpdateOverlay();
        }

        private void UpdateOverlay()
        {
            if (!isPlayingOverlay) return;
            if (!forcePregameOverlay && liveDriver != null && liveDriver.Session != null && liveDriver.Session.Current.phase == RackRushPhase.Charging)
            {
                isPlayingOverlay = false;
                return;
            }

            var rig = ResolveActiveRig();
            if (rig == null) return;
            if (overlayRig != rig || boundOverlayClip != activeClip || overlayBones == null)
            {
                if (!MotionPackLibrary.TryBindClipBones(rig, activeClip, out var bones, out var bindRotations))
                {
                    isPlayingOverlay = false;
                    forcePregameOverlay = false;
                    return;
                }
                overlayBones = bones;
                overlayBindRotations = bindRotations;
                overlayRig = rig;
                boundOverlayClip = activeClip;
            }

            clipElapsed += forcePregameOverlay ? Time.unscaledDeltaTime : Time.deltaTime;
            if (clipElapsed >= clipDuration)
            {
                isPlayingOverlay = false;
                forcePregameOverlay = false;
                return;
            }

            float t01 = Mathf.Clamp01(clipElapsed / clipDuration);
            // Smooth ease-in / ease-out envelope (kept full during pregame showcase)
            float env = forcePregameOverlay ? 1f : Mathf.Sin(t01 * Mathf.PI);
            MotionPackLibrary.ApplyBoundPose(rig, activeClip, overlayBones, overlayBindRotations,
                t01, blendWeight * env, loop: !forcePregameOverlay);
            EnforceFlatBindSoles(rig, 0f);
            SyncHeldBallAfterClip(rig);
        }

        /// <summary>Drives the active player's shot clip; returns true when it has taken over the rig this frame.</summary>
        private bool UpdateShotClip()
        {
            IsDrivingShotClip = false;
            if (forcePregameOverlay && isPlayingOverlay) return false;
            if (liveDriver == null || liveDriver.Session == null) return false;
            var session = liveDriver.Session;
            var snap = session.Current;

            ResolveShotPlayer(out MotionPackId clipId);
            if (!hasShotClip)
            {
                shotWeight = 0f;
                return false;
            }

            if (snap.runId != shotRunId)
            {
                shotRunId = snap.runId;
                chargeFrameValid = false;
                pendingTicks = 0f;
                releaseTick = -1;
                lastReleaseCount = 0;
                lastTick = snap.tick;
                shotWeight = 0f;
                useBaseJumpShot = false;
            }

            int tickDelta = snap.tick - lastTick;
            if (tickDelta < 0) tickDelta = 0;
            lastTick = snap.tick;
            float dt = snap.paused ? 0f : tickDelta / TicksPerSecond;

            var rig = ResolveActiveRig();
            if (rig == null || !BindShotRig(rig, clipId)) return false;

            if (presenter == null) presenter = liveDriver.GetComponent<RackRushScenePresenter>();
            if (presenter != null && presenter.BallReleasedTriggerCount > lastReleaseCount)
            {
                lastReleaseCount = presenter.BallReleasedTriggerCount;
                releaseTick = snap.tick;
                pendingTicks = 0f;
            }

            bool charging = snap.phase == RackRushPhase.Charging;
            bool pending = snap.releasePending;
            float afterRelease = releaseTick >= 0 ? (snap.tick - releaseTick) / TicksPerSecond : 0f;
            bool following = releaseTick >= 0 && afterRelease < 0.62f;
            bool inShot = charging || pending || following;

            // Keep the procedural pose through the money ball's follow-through.
            if (charging || pending) useBaseJumpShot = session.IsMoneyBallInHand;
            else if (!following) useBaseJumpShot = false;
            if (useBaseJumpShot)
            {
                shotWeight = 0f;
                chargeFrameValid = false;
                return false;
            }

            if (!inShot && shotWeight <= 0.001f)
            {
                IsDrivingShotClip = false;
                return false;
            }

            float target = 0f;
            if (inShot)
                target = following && afterRelease > 0.44f ? 1f - Mathf.Clamp01((afterRelease - 0.44f) / 0.18f) : 1f;
            float tau = target > shotWeight ? 0.16f : 0.15f;
            shotWeight = Mathf.MoveTowards(shotWeight, target, dt / tau);
            if (shotWeight <= 0.001f)
            {
                IsDrivingShotClip = false;
                return false;
            }

            shotFrame = EvaluateShotFrame(session, charging, pending, following, afterRelease, dt);
            float last = Mathf.Max(1f, shotClip.ParsedFrameCount - 1);
            float t01 = Mathf.Clamp01(shotFrame / last);
            int driven = MotionPackLibrary.ApplyBoundPose(rig, clipId, shotBones, shotBindRotations,
                t01, shotWeight, loop: false, driveMask: shotDriveMask);
            if (driven <= 0)
            {
                IsDrivingShotClip = false;
                return false;
            }

            // Re-lock world-space feet to flat bind-sole AFTER leg bones moved (exact Web tripo-avatar.js:851)
            float airbornePlantarDeg = (following && afterRelease < 0.44f)
                ? Mathf.Lerp(22f, 0f, Mathf.Clamp01(afterRelease / 0.44f))
                : 0f;
            EnforceFlatBindSoles(rig, airbornePlantarDeg);
            SyncHeldBallAfterClip(rig);

            isPlayingOverlay = false;
            IsDrivingShotClip = true;
            return true;
        }

        private float EvaluateShotFrame(RackRushSession session, bool charging, bool pending,
            bool following, float afterRelease, float dt)
        {
            float last = Mathf.Max(1f, shotClip.ParsedFrameCount - 1);
            float gather = Marker("gather", 0f, last);
            float dip = Marker("dip", last * 0.35f, last);
            float release = Marker("release", last * 0.60f, last);
            float apex = Marker("apex", last * 0.67f, last);
            float land = Marker("land", last * 0.83f, last);
            float end = Marker("end", last, last);

            if (pending)
            {
                pendingTicks += Mathf.Max(0f, dt) * TicksPerSecond;
                float from = chargeFrameValid ? chargeFrame : gather;
                return Mathf.Lerp(from, release, Mathf.Clamp01(pendingTicks / (0.11f * TicksPerSecond)));
            }

            if (charging)
            {
                pendingTicks = 0f;
                float ideal = Mathf.Max(1f, (float)session.CurrentIdealPower);
                float power = Mathf.Clamp01((float)(session.Charge01 * 100.0 / ideal));
                chargeFrame = power < 0.55f
                    ? Mathf.Lerp(gather, dip, power / 0.55f)
                    : Mathf.Lerp(dip, release - 1f, (power - 0.55f) / 0.45f);
                chargeFrameValid = true;
                return chargeFrame;
            }

            if (following)
            {
                pendingTicks = 0f;
                if (afterRelease < 0.14f) return Mathf.Lerp(release, apex, afterRelease / 0.14f);
                if (afterRelease < 0.48f) return Mathf.Lerp(apex, land, (afterRelease - 0.14f) / 0.34f);
                return Mathf.Lerp(land, end, Mathf.Clamp01((afterRelease - 0.48f) / 0.36f));
            }

            return chargeFrameValid ? chargeFrame : gather;
        }

        private float Marker(string key, float fallback, float last)
        {
            if (shotClip.Markers != null && shotClip.Markers.TryGetValue(key, out int frame))
                return Mathf.Clamp(frame, 0f, last);
            return Mathf.Clamp(fallback, 0f, last);
        }

        private void ResolveShotPlayer(out MotionPackId clipId)
        {
            clipId = default;
            hasShotClip = false;
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
            string id = roster != null ? roster.ActivePlayerId : null;
            if (string.IsNullOrEmpty(id)) return;

            switch (id)
            {
                case "jean":
                    clipId = MotionPackId.JeanTmacShot;
                    break;
                case "nvidia23":
                    clipId = MotionPackId.Nvidia23KbShot;
                    break;
                case "star1":
                case "star3":
                case "star15":
                    clipId = MotionPackId.TextMotion0Shot;
                    break;
                default:
                    if (id != shotPlayerId)
                    {
                        shotPlayerId = id;
                        shotBones = null;
                        shotWeight = 0f;
                        chargeFrameValid = false;
                    }
                    return;
            }

            hasShotClip = true;
            if (id != shotPlayerId)
            {
                shotPlayerId = id;
                shotBones = null;
                shotWeight = 0f;
                chargeFrameValid = false;
            }
        }

        private bool BindShotRig(Transform rig, MotionPackId clipId)
        {
            if (shotBones != null && cachedShotRig == rig && shotClipId == clipId) return true;
            if (!MotionPackLibrary.TryLoad(clipId, out var clip) ||
                !MotionPackLibrary.TryBindClipBones(rig, clipId, out var bones, out var bindRotations))
            {
                shotBones = null;
                cachedShotRig = null;
                return false;
            }

            shotClipId = clipId;
            shotClip = clip;
            shotBones = bones;
            shotBindRotations = bindRotations;
            cachedShotRig = rig;
            shotDriveMask = BuildShotDriveMask(clip, excludeArms: clipId == MotionPackId.TextMotion0Shot);
            return true;
        }

        private static bool[] BuildShotDriveMask(MotionClipAsset clip, bool excludeArms)
        {
            var mask = new bool[clip.Bones.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                bool excluded = false;
                string boneName = clip.Bones[i];
                for (int f = 0; f < ExcludedFootBones.Length; f++)
                {
                    if (string.Equals(boneName, ExcludedFootBones[f], System.StringComparison.Ordinal))
                    {
                        excluded = true;
                        break;
                    }
                }
                if (!excluded && excludeArms)
                {
                    for (int a = 0; a < ShotArmBones.Length; a++)
                    {
                        if (string.Equals(boneName, ShotArmBones[a], System.StringComparison.Ordinal))
                        {
                            excluded = true;
                            break;
                        }
                    }
                }
                mask[i] = !excluded;
            }
            return mask;
        }

        private static void EnforceFlatBindSoles(Transform rig, float airbornePlantarDeg)
        {
            if (rig == null) return;
            var shotCtrl = rig.GetComponent<AvatarShotMotionController>();
            if (shotCtrl != null)
            {
                shotCtrl.EnforceGroundedBindSoles(airbornePlantarDeg);
            }
        }

        private void SyncHeldBallAfterClip(Transform rig)
        {
            if (rig == null || liveDriver == null || liveDriver.Session == null || !liveDriver.Session.HasHeldBall) return;
            var shotCtrl = rig.GetComponent<AvatarShotMotionController>();
            if (shotCtrl == null) return;
            var anim = rig.GetComponent<TrainingGymShooterAnimator>();
            AvatarShotPhase phase = anim != null ? anim.CurrentPhase : AvatarShotPhase.Catch;
            shotCtrl.SyncHeldBallToCurrentHand(phase);
        }

        private Transform ResolveActiveRig()
        {
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
            string id = roster != null ? roster.ActivePlayerId : null;
            if (!string.IsNullOrEmpty(id))
            {
                var spawned = GameObject.Find("ActiveShooter_" + id);
                if (spawned != null) return spawned.transform;
            }
            var fallback = GameObject.Find("TrainingGymShooterAvatar");
            return fallback != null ? fallback.transform : null;
        }
    }
}
