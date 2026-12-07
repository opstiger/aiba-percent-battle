// TT-07 panoramic call-for-ball controller. Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Mount on any active GameObject in the TrainingGym scene. It arms itself when
// a Panoramic run starts (no engine flag needed to activate) and needs no HUD
// changes: it draws its own guide line and its own "要球" hot-zone button
// (IMGUI, same PhoneMenu style as TrainingGymHudPlaceholder / TT-06).
//
// Flow (frozen web v2.49.16 src/modes/panoramic.js + src/vision.js +
// src/rendering/motion.js):
//   Idle -> AwaitingCall -> Passing -> Caught (stance locked) -> AwaitingCall.
// After each panoramic shot lands, the next ball is NOT served automatically:
//   - body control: stop, raise one hand to face side, hold 240 ms -> the
//     teammate pass starts (visionPanoramicPose raised test + 240 ms hold).
//   - touch: tap the "要球" hot zone (the tap also requires the player to be
//     stopped first — the task's one-tap call, not Web's immediate serve).
// The pass ball flies from a sideline teammate point (lerp + sin arc, Web
// passFlightSeconds) and the player can shoot only once it is caught, at
// which point the stance locks until the ball leaves the hands.
//
// Out of scope by design (other owners): arena audio enter/leave
// (TrainingGymAudioHaptics / TT-03 V3 engine), the passer character figure
// (there is no passer in the Unity scene yet — the pass starts from the
// assumed sideline point in PanoramicCallForBallRules.PasserPoint; a real
// passer figure can take over that point later), the gyro heading feed into
// PanoramicArcController (whoever feeds headings, the stance lock freezes the
// arc at the rules level), and HUD score text (exposed as GuideText).
using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Panoramic call-for-ball + teammate pass + stance lock, locked 1:1 to
    /// frozen web v2.49.16 panoramic.js / vision.js / motion.js.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PanoramicCallForBallController : MonoBehaviour
    {
        public enum CallPhase
        {
            Idle,
            AwaitingCall,
            Passing,
            Caught
        }

        public enum ControlKind
        {
            Touch,
            Vision
        }

        /// <summary>
        /// Indices into VisionStateModel.LatestSkeleton's 12 normalized points.
        /// The native bridge's 12-point layout is NOT documented in the repo, so
        /// every index defaults to -1 (unmapped): the vision gesture stays
        /// unavailable and the touch hot zone is the fallback until Codex/AGY
        /// confirm the layout and set these indices (or set VisionFrameSource).
        /// Do NOT guess indices — a wrong map silently misreads the gesture.
        /// </summary>
        [Serializable]
        public struct VisionSkeletonIndices
        {
            public int Nose;
            public int ShoulderLeft;
            public int ShoulderRight;
            public int HipLeft;
            public int HipRight;
            public int WristLeft;
            public int WristRight;

            public static VisionSkeletonIndices Unmapped => new VisionSkeletonIndices
            {
                Nose = -1,
                ShoulderLeft = -1,
                ShoulderRight = -1,
                HipLeft = -1,
                HipRight = -1,
                WristLeft = -1,
                WristRight = -1
            };

            public bool IsComplete =>
                Nose >= 0 && ShoulderLeft >= 0 && ShoulderRight >= 0 &&
                HipLeft >= 0 && HipRight >= 0 && WristLeft >= 0 && WristRight >= 0;
        }

        /// <summary>Raised when a call (gesture hold or tap) starts the pass.</summary>
        public event Action BallCalled;

        /// <summary>Raised when the pass arrives and the ball is in hand.</summary>
        public event Action BallCaught;

        /// <summary>
        /// Optional vision-frame override. When set, it replaces the skeleton
        /// adapter entirely — the native bridge owner can feed body frames
        /// directly without touching this controller.
        /// </summary>
        public Func<PanoramicBodyFrame> VisionFrameSource { get; set; }

        /// <summary>
        /// Skeleton index map for the default adapter. Unmapped by default (see
        /// VisionSkeletonIndices). Set once Codex/AGY confirm the bridge layout.
        /// </summary>
        public VisionSkeletonIndices SkeletonMap { get; set; } = VisionSkeletonIndices.Unmapped;

        /// <summary>Force touch mode (editor testing without a camera feed).</summary>
        public bool ForceTouchMode { get; set; }

        public CallPhase Phase { get; private set; } = CallPhase.Idle;
        public ControlKind Control { get; private set; } = ControlKind.Touch;

        /// <summary>True when the vision gesture path can fire right now.</summary>
        public bool VisionGestureAvailable { get; private set; }

        /// <summary>Gesture hold progress 0..1 (vision.js progress).</summary>
        public double CallProgress01 => hold.Progress01;

        /// <summary>Current guide line, Web wording (panoramic.js / vision.js).</summary>
        public string GuideText => BuildGuideText();

        private TrainingGymRackRushDriver driver;
        private TrainingGymShooterAnimator playerAnimator;
        private AvatarBodyProfile playerProfile;
        private VisionGuideController visionGuide;

        private readonly CallForBallHold hold = new CallForBallHold();
        private readonly SettleTimer settle = new SettleTimer();
        private long armedRunId;
        private int lastAttempts;
        private bool shotInFlight;
        private float nextBallTimer;
        private double lastAngleRad;
        private bool hasLastAngle;

        private GameObject passBall;
        private Vector3 passFrom;
        private Vector3 passTo;
        private float passT;
        private float passDur;
        private float serveRetryDeadline = -1f;
        private bool retryingServe;

        private void Awake()
        {
            driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            playerAnimator = FindFirstObjectByType<TrainingGymShooterAnimator>();
            if (playerAnimator != null)
                playerProfile = playerAnimator.GetComponent<AvatarBodyProfile>();
            visionGuide = FindFirstObjectByType<VisionGuideController>();
        }

        private void Update()
        {
            if (driver == null)
                driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null)
                return;
            if (playerAnimator == null)
            {
                playerAnimator = FindFirstObjectByType<TrainingGymShooterAnimator>();
                if (playerAnimator != null && playerProfile == null)
                    playerProfile = playerAnimator.GetComponent<AvatarBodyProfile>();
            }
            if (visionGuide == null)
                visionGuide = FindFirstObjectByType<VisionGuideController>();

            var session = driver.Session;
            if (session == null || driver.IsInMenu)
            {
                Disarm();
                return;
            }
            if (session.Mode != GameModeKind.Panoramic)
            {
                Disarm();
                return;
            }

            // TT-05 pattern: re-assert the driving flag every frame so a rebuilt
            // session (SetMode) keeps the gate on while this controller is mounted.
            session.PanoramicCallForBallDriven = true;

            long runId = session.Current.runId;
            if (runId == 0)
            {
                // Menu / pre-start: keep the flag so BeginLevel skips the first
                // auto-serve, but no pass logic yet.
                Phase = CallPhase.Idle;
                return;
            }
            if (runId != armedRunId)
                BeginRun(session, runId);
            if (driver.IsGameplayPaused)
                return;

            float dt = Time.deltaTime;
            UpdateStill(session, dt);
            UpdateControlKind();
            UpdateVisionAvailability();

            switch (Phase)
            {
                case CallPhase.AwaitingCall:
                    UpdateAwaitingCall(session, dt);
                    break;
                case CallPhase.Passing:
                    UpdatePassing(session, dt);
                    break;
                case CallPhase.Caught:
                    UpdateCaught(session, dt);
                    break;
            }
        }

        private void OnGUI()
        {
            if (Phase == CallPhase.Idle || driver == null || driver.IsGameplayPaused)
                return;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(
                safe.x,
                Screen.height - (safe.y + safe.height),
                safe.width,
                safe.height
            );
            float scale = PhoneMenu.Scale(safeGui);

            var guideStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15 * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = PhoneMenu.Gold }
            };
            GUI.Label(
                new Rect(safeGui.x, safeGui.y + 200f * scale, safeGui.width, 30f * scale),
                GuideText,
                guideStyle
            );

            if (Phase != CallPhase.AwaitingCall)
                return;

            float btnW = Mathf.Min(320f * scale, safeGui.width * 0.66f);
            float btnH = 56f * scale;
            Rect btnRect = new Rect(
                safeGui.center.x - btnW / 2f,
                safeGui.y + safeGui.height - 190f * scale,
                btnW,
                btnH
            );
            var btnStyle = PhoneMenu.ButtonStyle(scale);
            if (PhoneMenu.Button(btnRect, "要球 →", btnStyle, primary: true))
                RequestPassByTap();
        }

        /// <summary>Touch hot zone: one tap calls for the ball (task spec).</summary>
        public void RequestPassByTap()
        {
            if (Phase != CallPhase.AwaitingCall)
                return;
            TryStartPass();
        }

        private void BeginRun(RackRushSession session, long runId)
        {
            armedRunId = runId;
            lastAttempts = session.Attempts;
            shotInFlight = false;
            nextBallTimer = 0f;
            hold.Reset();
            settle.Reset();
            CancelPassBall();

            if (session.BallInFlight || session.ReleasePending)
            {
                // Mounted mid-shot: wait for the flight to end, then queue.
                Phase = CallPhase.Caught;
                shotInFlight = session.BallInFlight;
                session.PanoramicStationLocked = false;
                return;
            }
            if (session.HasHeldBall)
            {
                // First ball was already served before arming (e.g. mounted
                // mid-run): treat it as caught and lock the stance.
                Phase = CallPhase.Caught;
                session.PanoramicStationLocked = true;
                return;
            }
            QueueNextBall();
        }

        private void QueueNextBall()
        {
            if (Phase == CallPhase.AwaitingCall)
                return;
            Phase = CallPhase.AwaitingCall;
            hold.Reset();
            CancelPassBall();
            serveRetryDeadline = -1f;
            retryingServe = false;
            var session = driver != null ? driver.Session : null;
            if (session != null)
                session.PanoramicStationLocked = false;
        }

        private void UpdateStill(RackRushSession session, float dt)
        {
            double angle = session.Panoramic.CurrentAngleRad;
            if (!hasLastAngle)
            {
                lastAngleRad = angle;
                hasLastAngle = true;
                return;
            }
            bool walking = PanoramicCallForBallRules.IsWalking(angle - lastAngleRad, dt);
            lastAngleRad = angle;
            settle.Step(dt, walking);
        }

        private void UpdateControlKind()
        {
            if (ForceTouchMode)
            {
                Control = ControlKind.Touch;
                return;
            }
            bool visionActive = visionGuide != null &&
                visionGuide.Model.State == VisionSessionState.TrackingActive;
            Control = visionActive ? ControlKind.Vision : ControlKind.Touch;
        }

        private void UpdateVisionAvailability()
        {
            if (Control != ControlKind.Vision)
            {
                VisionGestureAvailable = false;
                return;
            }
            VisionGestureAvailable = ReadVisionFrame().HasBody;
        }

        private void UpdateAwaitingCall(RackRushSession session, float dt)
        {
            if (Control != ControlKind.Vision)
                return;

            var frame = ReadVisionFrame();
            bool stationary = settle.IsSettled
                && !session.Charging && !session.BallInFlight && !session.ReleasePending;
            bool canCall = VisionGestureAvailable && stationary;
            long nowMs = (long)(Time.realtimeSinceStartup * 1000.0);
            if (hold.Update(nowMs, canCall, PanoramicCallForBallRules.IsHandRaised(frame)))
            {
                if (TryStartPass())
                    hold.Reset();
            }
        }

        private void UpdatePassing(RackRushSession session, float dt)
        {
            if (passBall == null)
            {
                if (retryingServe)
                    ArrivePass(session);
                else
                    QueueNextBall();
                return;
            }

            passT += dt;
            double k = passDur > 0f ? passT / passDur : 1.0;
            // Web updatePanoramic: the pass target follows the player.
            passTo = CurrentCatchPoint();
            CourtPoint from = ToCourtPoint(passFrom);
            CourtPoint to = ToCourtPoint(passTo);
            CourtPoint pos = PanoramicCallForBallRules.PassPosition(from, to, k);
            passBall.transform.position = new Vector3((float)pos.x, (float)pos.y, (float)pos.z);
            passBall.transform.Rotate(-10f * dt, 0f, 0f);

            if (k < 1.0)
                return;

            ArrivePass(session);
        }

        private void UpdateCaught(RackRushSession session, float dt)
        {
            // The stance lock follows the held ball exactly: locked while the
            // ball is in hand, released the moment it leaves the hands.
            session.PanoramicStationLocked = session.HasHeldBall;

            bool inFlight = session.BallInFlight;
            if (inFlight)
                shotInFlight = true;
            else if (shotInFlight)
            {
                shotInFlight = false;
                nextBallTimer = (float)PanoramicCallForBallRules.NextBallDelaySeconds;
            }

            if (session.Attempts > lastAttempts)
                lastAttempts = session.Attempts;

            if (nextBallTimer > 0f)
            {
                nextBallTimer -= dt;
                if (nextBallTimer <= 0f && !session.BallInFlight && !session.ReleasePending)
                    QueueNextBall();
            }
        }

        private bool TryStartPass()
        {
            if (Phase != CallPhase.AwaitingCall || driver == null)
                return false;
            var session = driver.Session;
            if (session == null || driver.IsGameplayPaused)
                return false;
            if (!settle.IsSettled || session.Charging || session.BallInFlight || session.ReleasePending)
                return false;

            Vector3 playerPos = PlayerGroundPosition();
            double facing = PlayerFacingRad(playerPos);
            CourtPoint playerPoint = ToCourtPoint(playerPos);
            CourtPoint from = PanoramicCallForBallRules.PasserPoint(playerPoint, facing);
            CourtPoint to = PanoramicCallForBallRules.CatchPoint(playerPoint, facing);
            double distance = Math.Sqrt(
                (to.x - from.x) * (to.x - from.x) +
                (to.y - from.y) * (to.y - from.y) +
                (to.z - from.z) * (to.z - from.z));
            passDur = (float)PanoramicCallForBallRules.PassFlightSeconds(distance);
            passFrom = new Vector3((float)from.x, (float)from.y, (float)from.z);
            passTo = CurrentCatchPoint();
            passT = 0f;
            serveRetryDeadline = -1f;

            SpawnPassBall(passFrom);
            Phase = CallPhase.Passing;
            BallCalled?.Invoke();
            return true;
        }

        private void ArrivePass(RackRushSession session)
        {
            CancelPassBall();
            if (session.ServePanoramicBall())
            {
                retryingServe = false;
                Phase = CallPhase.Caught;
                session.PanoramicStationLocked = true;
                lastAttempts = session.Attempts;
                BallCaught?.Invoke();
                return;
            }

            // Too early (pickup delay not elapsed yet) — retry briefly; the
            // ball already arrived visually, so no new flight is needed.
            if (serveRetryDeadline < 0f)
                serveRetryDeadline = Time.realtimeSinceStartup + 1.0f;
            if (Time.realtimeSinceStartup < serveRetryDeadline)
            {
                retryingServe = true;
                return;
            }
            retryingServe = false;
            serveRetryDeadline = -1f;
            QueueNextBall();
        }

        private void SpawnPassBall(Vector3 at)
        {
            CancelPassBall();
            passBall = new GameObject("PanoPassBall");
            passBall.AddComponent<MeshFilter>();
            passBall.AddComponent<MeshRenderer>();
            BasketballFactory.Apply(passBall);
            passBall.transform.localScale = Vector3.one * BasketballFactory.VisualDiameter;
            passBall.transform.position = at;
        }

        private void CancelPassBall()
        {
            if (passBall != null)
            {
                Destroy(passBall);
                passBall = null;
            }
        }

        private Vector3 PlayerGroundPosition()
        {
            if (playerAnimator != null)
            {
                Vector3 p = playerAnimator.transform.position;
                return new Vector3(p.x, 0f, p.z);
            }
            var session = driver != null ? driver.Session : null;
            if (session != null)
            {
                CourtPoint origin = session.CurrentShooterOrigin;
                return new Vector3((float)origin.x, 0f, (float)origin.z);
            }
            return Vector3.zero;
        }

        private double PlayerFacingRad(Vector3 playerPos)
        {
            if (playerAnimator != null)
            {
                Vector3 fwd = playerAnimator.transform.forward;
                return Math.Atan2(fwd.x, fwd.z);
            }
            return PanoramicCallForBallRules.FacingTowardHoopRad(ToCourtPoint(playerPos));
        }

        private Vector3 CurrentCatchPoint()
        {
            // The held-ball anchor is where the ball sits once caught; prefer it
            // when the player profile exposes one, else the chest point.
            if (playerProfile != null && playerProfile.heldBall != null)
                return playerProfile.heldBall.position;
            Vector3 playerPos = PlayerGroundPosition();
            double facing = PlayerFacingRad(playerPos);
            CourtPoint catchPoint = PanoramicCallForBallRules.CatchPoint(ToCourtPoint(playerPos), facing);
            return new Vector3((float)catchPoint.x, (float)catchPoint.y, (float)catchPoint.z);
        }

        private PanoramicBodyFrame ReadVisionFrame()
        {
            if (VisionFrameSource != null)
                return VisionFrameSource();
            if (visionGuide == null || !SkeletonMap.IsComplete)
                return PanoramicBodyFrame.Empty;

            Vector2[] points = visionGuide.Model.LatestSkeleton;
            if (points == null)
                return PanoramicBodyFrame.Empty;
            if (SkeletonMap.Nose >= points.Length || SkeletonMap.ShoulderLeft >= points.Length ||
                SkeletonMap.ShoulderRight >= points.Length || SkeletonMap.HipLeft >= points.Length ||
                SkeletonMap.HipRight >= points.Length || SkeletonMap.WristLeft >= points.Length ||
                SkeletonMap.WristRight >= points.Length)
                return PanoramicBodyFrame.Empty;

            double noseY = points[SkeletonMap.Nose].y;
            double shoulderY = (points[SkeletonMap.ShoulderLeft].y + points[SkeletonMap.ShoulderRight].y) * 0.5;
            double shoulderW = Math.Abs(points[SkeletonMap.ShoulderLeft].x - points[SkeletonMap.ShoulderRight].x);
            double hipW = Math.Abs(points[SkeletonMap.HipLeft].x - points[SkeletonMap.HipRight].x);
            shoulderW = Math.Max(shoulderW, Math.Max(hipW * 0.85, 0.12));
            double hipY = (points[SkeletonMap.HipLeft].y + points[SkeletonMap.HipRight].y) * 0.5;
            double bodyH = Math.Max(0.16, Math.Min(0.5, hipY - shoulderY));
            return new PanoramicBodyFrame(
                true, noseY, shoulderY, shoulderW, bodyH,
                true, points[SkeletonMap.WristLeft].x, points[SkeletonMap.WristLeft].y,
                true, points[SkeletonMap.WristRight].x, points[SkeletonMap.WristRight].y);
        }

        private string BuildGuideText()
        {
            switch (Phase)
            {
                case CallPhase.Passing:
                    return "接球中";
                case CallPhase.Caught:
                    return "停稳 · 双手合到腰前蓄力";
                case CallPhase.AwaitingCall:
                    if (Control == ControlKind.Vision)
                    {
                        if (!VisionGestureAvailable)
                            return "体感未就绪 · 点「要球」";
                        string label = settle.IsSettled
                            ? "单手举到脸侧，稍停一下要球"
                            : "自由走位 · 停稳后举手要球";
                        if (hold.Progress01 > 0.0)
                            label += " · " + Mathf.RoundToInt((float)hold.Progress01 * 100f) + "%";
                        return label;
                    }
                    return settle.IsSettled ? "点「要球」让队友传球" : "先停稳，再点「要球」";
                default:
                    return string.Empty;
            }
        }

        private void Disarm()
        {
            if (Phase == CallPhase.Idle && armedRunId == 0)
                return;
            Phase = CallPhase.Idle;
            armedRunId = 0;
            lastAttempts = 0;
            shotInFlight = false;
            nextBallTimer = 0f;
            hold.Reset();
            settle.Reset();
            hasLastAngle = false;
            CancelPassBall();
            serveRetryDeadline = -1f;
            retryingServe = false;
            var session = driver != null ? driver.Session : null;
            if (session != null)
            {
                session.PanoramicCallForBallDriven = false;
                session.PanoramicStationLocked = false;
            }
        }

        private static CourtPoint ToCourtPoint(Vector3 v) =>
            new CourtPoint { x = v.x, y = v.y, z = v.z };
    }
}
