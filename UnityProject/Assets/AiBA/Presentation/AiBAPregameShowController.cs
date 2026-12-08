using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// U-PREGAME-01 · Unified pregame intro show + skippable button + 3-2-1-GO countdown
    /// for RackRushClassic, RackRushSpeed100, PercentBattle, and ThreePointContest.
    /// Ports Web src/presentation/pregame.js:334-366, 969-1026 and src/modes/rack-rush.js:310-352:
    ///   - Act 0 (0..3.10s): PregameDunkAj clip + dunkBulletCam sweep framing shooter -> hoop
    ///   - Act 1 (3.10..6.00s): Dances / TextMotion0Shot clip + lowHeroArc orbiting shooter center
    /// </summary>
    public sealed class AiBAPregameShowController : MonoBehaviour
    {
        public enum PregamePhase
        {
            Idle = 0,
            Show = 1,
            Countdown = 2
        }

        // Web pregameBuildShots: Act 0 dunk = 3.10s, Act 1 hero showcase = 2.90s -> total 6.00s; flowerCourt = 8.30s.
        public const float Act0Duration = 3.10f;
        public const float StandardShowDuration = 6.0f;
        public const float MeadowShowDuration = 8.3f;
        // Web countdownRackRush: 3 * 650ms ticks + 450ms GO ~ 2.40s active 3-2-1-GO.
        public const float CountdownDuration = 2.4f;

        private TrainingGymRackRushDriver driver;
        private TrainingGymCameraRig cameraRig;
        private WebParityMatchPopsController pops;
        private VenuePresetManager venues;
        private MotionPackPlaybackDriver motionDriver;
        private PlayerRosterSwitcher roster;

        private long lastRunId = -1;
        private float phaseElapsed;
        private float activeShowDuration = StandardShowDuration;
        private GymCameraPreset savedCameraPreset = GymCameraPreset.Match;
        private int activeActIndex = -1;
        private MotionPackId act1Clip = MotionPackId.Dances;

        public PregamePhase Phase { get; private set; } = PregamePhase.Idle;
        public float ActiveShowDuration => activeShowDuration;
        public float PhaseElapsed => phaseElapsed;
        public int ActiveActIndex => activeActIndex;

        /// <summary>
        /// M31-2 · Web main path has no MATCHUP interstitial: the run starts right after the mode tap.
        /// Kept false on the shipping main path; editor verification can flip it on.
        /// </summary>
        public bool AutoBeginOnNewRun { get; set; }

        public static bool SupportsMode(GameModeKind mode) =>
            mode == GameModeKind.RackRushClassic ||
            mode == GameModeKind.RackRushSpeed100 ||
            mode == GameModeKind.PercentBattle ||
            mode == GameModeKind.ThreePointContest;

        private void Awake()
        {
            ResolveDependencies();
        }

        private void OnDisable()
        {
            if (Phase != PregamePhase.Idle)
                ReleaseToPlay();
        }

        private void Update()
        {
            ResolveDependencies();
            if (driver == null || driver.Session == null) return;

            if (driver.IsInMenu || driver.IsResultVisible)
            {
                if (Phase != PregamePhase.Idle)
                    ReleaseToPlay();
                lastRunId = -1;
                return;
            }

            var session = driver.Session;
            long runId = session.Current.runId;
            if (runId != lastRunId)
            {
                lastRunId = runId;
                if (runId >= 0 && AutoBeginOnNewRun && SupportsMode(session.Mode))
                {
                    bool isMeadow = venues != null && venues.ActiveVenue == VenuePresetKind.FlowerCourt;
                    BeginPregame(session.Mode, isMeadow);
                }
                else if (Phase != PregamePhase.Idle)
                {
                    ReleaseToPlay();
                }
            }

            if (Phase != PregamePhase.Idle)
            {
                if (driver.IsGameplayPaused) return;
                TickPregame(Time.unscaledDeltaTime);
            }
        }

        public void BeginForTest(GameModeKind mode, bool isMeadow = false)
        {
            ResolveDependencies();
            if (!SupportsMode(mode)) return;
            BeginPregame(mode, isMeadow);
        }

        public void TickForTest(float dt)
        {
            if (Phase != PregamePhase.Idle)
                TickPregame(dt);
        }

        public void SkipShow()
        {
            if (Phase == PregamePhase.Idle) return;
            ReleaseToPlay();
        }

        public void DrawSkipButton(Rect safeGui, float scale)
        {
            if (Phase != PregamePhase.Show) return;

            // Web src/presentation/pregame.js:972-975 (#pregameSkip bottom-right)
            float w = 104f * scale;
            float h = 36f * scale;
            float x = safeGui.xMax - w - 14f * scale;
            float y = safeGui.yMax - h - 22f * scale;
            var rect = new Rect(x, y, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.86f);
            WebParityHudRenderer.DrawBorderedBox(
                rect,
                new Color(0.082f, 0.098f, 0.133f, 0.94f),
                new Color(0.467f, 0.906f, 1.000f, 0.72f),
                1.5f * scale);
            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(13f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.95f, 0.97f, 1f, 1f) }
            };
            Font cjk = WebParityHudRenderer.GetCjkFont();
            if (cjk != null) st.font = cjk;
            string label = AiBALocalization.Current == AiBALanguage.ZhCN ? "跳过 ≫" : "SKIP ≫";
            WebParityHudRenderer.DrawShadowLabel(rect, label, st, 1.5f * scale);
            GUI.color = prev;

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                SkipShow();
        }

        private void BeginPregame(GameModeKind mode, bool isMeadow)
        {
            activeShowDuration = isMeadow ? MeadowShowDuration : StandardShowDuration;
            phaseElapsed = 0f;
            Phase = PregamePhase.Show;
            activeActIndex = 0;
            act1Clip = ((int)(Time.unscaledTime * 10f) % 2 == 0)
                ? MotionPackId.Dances
                : MotionPackId.TextMotion0Shot;

            if (cameraRig != null)
            {
                savedCameraPreset = cameraRig.ActivePreset;
                ApplyChoreographedCamera(0, 0f);
            }
            driver?.SetPregameLocked(true);
            pops?.StopCountdown();
            motionDriver?.PlayOverlay(MotionPackId.PregameDunkAj, Act0Duration, 1f, forceDuringPregame: true);
        }

        private void TickPregame(float dt)
        {
            if (dt < 0f) dt = 0f;
            phaseElapsed += dt;

            if (Phase == PregamePhase.Show)
            {
                if (phaseElapsed >= activeShowDuration)
                {
                    motionDriver?.StopOverlay();
                    cameraRig?.ClearCustomPregameCamera();
                    if (cameraRig != null)
                        cameraRig.SetCameraPreset(savedCameraPreset);
                    Phase = PregamePhase.Countdown;
                    activeActIndex = -1;
                    phaseElapsed = 0f;
                    pops?.StartMatchCountdown(3);
                    FindFirstObjectByType<AiBAVenueAudioEngineV3>()?.PlayPregameCountdown();
                    return;
                }

                int targetAct = phaseElapsed < Act0Duration ? 0 : 1;
                if (targetAct != activeActIndex)
                {
                    activeActIndex = targetAct;
                    float act1Len = Mathf.Max(0.5f, activeShowDuration - Act0Duration);
                    motionDriver?.PlayOverlay(act1Clip, act1Len, 1f, forceDuringPregame: true);
                }

                float actU = activeActIndex == 0
                    ? Mathf.Clamp01(phaseElapsed / Act0Duration)
                    : Mathf.Clamp01((phaseElapsed - Act0Duration) / Mathf.Max(0.5f, activeShowDuration - Act0Duration));
                ApplyChoreographedCamera(activeActIndex, actU);
                return;
            }

            if (Phase == PregamePhase.Countdown)
            {
                bool popsFinished = pops != null && !pops.IsCountdownActive && phaseElapsed >= 0.5f;
                if (phaseElapsed >= CountdownDuration || popsFinished)
                    ReleaseToPlay();
            }
        }

        private void ApplyChoreographedCamera(int actIdx, float u)
        {
            if (cameraRig == null) return;

            Vector3 shooterPos = ResolveActiveShooterPos();
            Vector3 hoopPos = new Vector3(TrainingGymConfig.HoopCenter.x, 2.75f, TrainingGymConfig.HoopCenter.z);
            Vector3 toHoop = hoopPos - shooterPos;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.forward;
            toHoop.Normalize();
            Vector3 sideRight = Vector3.Cross(Vector3.up, toHoop).normalized;

            if (actIdx == 0)
            {
                // Act 0: dunkBulletCam — sweeps from shooter flank toward hoop rim apex with dramatic bullet-cam FOV push
                Vector3 focus = Vector3.Lerp(shooterPos + Vector3.up * 1.35f, hoopPos, u * 0.85f);
                float angle = Mathf.Lerp(-0.55f, 0.65f, u);
                float dist = Mathf.Lerp(4.2f, 3.3f, Mathf.Sin(u * Mathf.PI));
                Vector3 camPos = focus - toHoop * (Mathf.Cos(angle) * dist) + sideRight * (Mathf.Sin(angle) * dist) + Vector3.up * Mathf.Lerp(0.15f, 0.85f, u);
                camPos.y = Mathf.Max(1.05f, camPos.y);
                float fov = Mathf.Lerp(50f, 42f, Mathf.Sin(u * Mathf.PI));
                cameraRig.SetCustomPregameCamera(camPos, focus, fov);
            }
            else
            {
                // Act 1: lowHeroArc — cleanly orbits active shooter center so player is centered in frame
                Vector3 heroCenter = shooterPos + Vector3.up * 1.15f;
                float arcAngle = Mathf.Lerp(-0.85f, 0.75f, u);
                float dist = 3.25f;
                Vector3 camPos = heroCenter + toHoop * (Mathf.Cos(arcAngle) * dist) + sideRight * (Mathf.Sin(arcAngle) * dist) - Vector3.up * 0.15f;
                camPos.y = Mathf.Max(0.85f, camPos.y);
                cameraRig.SetCustomPregameCamera(camPos, heroCenter, 46f);
            }
        }

        private Vector3 ResolveActiveShooterPos()
        {
            if (roster != null && roster.ActiveShooterObject != null)
                return new Vector3(roster.ActiveShooterObject.transform.position.x, 0f, roster.ActiveShooterObject.transform.position.z);
            int idx = Mathf.Clamp(cameraRig != null ? cameraRig.ActiveSpotIndex : 2, 0, TrainingGymConfig.Racks.Length - 1);
            return TrainingGymConfig.Racks[idx].Position;
        }

        private void ReleaseToPlay()
        {
            motionDriver?.StopOverlay();
            cameraRig?.ClearCustomPregameCamera();
            if (cameraRig != null && cameraRig.ActivePreset == GymCameraPreset.PregameOrbit)
                cameraRig.SetCameraPreset(savedCameraPreset);
            pops?.StopCountdown();
            Phase = PregamePhase.Idle;
            activeActIndex = -1;
            phaseElapsed = 0f;
            driver?.SetPregameLocked(false);
        }

        private void ResolveDependencies()
        {
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (pops == null) pops = FindFirstObjectByType<WebParityMatchPopsController>();
            if (venues == null) venues = FindFirstObjectByType<VenuePresetManager>();
            if (motionDriver == null) motionDriver = FindFirstObjectByType<MotionPackPlaybackDriver>();
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
        }
    }
}
