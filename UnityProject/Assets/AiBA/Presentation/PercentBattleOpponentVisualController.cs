// TT-05 · Percent Battle visible AI opponent (Day-2 queue item 3, P0).
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Replaces the pure number tick-up (ClassicRackRush.AdvanceBattleOpponent) with a visible
// AI star opponent that walks to a spot, receives a pass, loads, fires a real ballistic
// ball, lands and cools — the web's opponent.js state machine, driven by
// PercentBattleOpponentRules (AiBA.Gameplay, no UnityEngine).
//
// Score rules are NOT changed here: the session still owns OpponentScore, SuperStock,
// SuperStreak, milestones and the finish. This controller only drives attempts visually
// and reports each resolved shot through RackRushSession.ReportOpponentShotResult.
// While a battle run is active it sets OpponentVisualDriven on the session, which
// suspends the numeric simulation; the flag is default-off, so every other mode
// behaves exactly as before.
//
// Wiring (Codex/AGY): add this component to any active GameObject in the TrainingGym
// scene (e.g. next to TrainingGymHudPlaceholder). No scene prefab is created here.
// Two-player screenshots, Unity compile and git commit are Codex/AGY's job.

using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>Visible opponent phases — web OPP.phase in opponent.js.</summary>
    public enum PercentBattleOpponentPhase
    {
        Idle,
        Walk,
        Receive,
        Load,
        Land,
        Cool
    }

    /// <summary>
    /// Visible AI opponent for Percent Battle. Clones the TrainingGym shooter avatar
    /// (same Mixamo rig + AvatarShotMotionController procedural shot motion) instead of
    /// building a second character system, and flies one BasketballFactory ball on the
    /// web's analytic ballistic arc. If no shooter avatar exists in the scene the
    /// controller still runs the full decision + ball logic (IsVisualOnly == true) so
    /// the mode never breaks on a missing rig.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PercentBattleOpponentVisualController : MonoBehaviour
    {
        // Web COURT bounds (TrainingGymConfig): halfWidth 7.62, nearBaseline -9.58.
        // playMaxZ is the halfcourt spot's z (game-config.js HALFCOURT.p = COURT.playMaxZ).
        private const double HalfWidthMeters = 7.62;
        private const double NearBaselineZ = -9.58;
        private const double PlayMaxZ = 4.245;
        private const double BallRestRadiusMeters = 0.16;
        private const double FlightBallLifeSeconds = 1.6; // web ball life
        private const float StrideLengthMeters = 0.75f;

        [SerializeField] private string opponentLegendId = "durant";

        /// <summary>Resolved shot: spot index, made, points. Wire to crowd / audio / HUD here.</summary>
        public event Action<int, bool, int> OpponentShotResolved;

        public bool IsActive { get; private set; }
        public bool IsVisualOnly { get; private set; }
        public PercentBattleOpponentPhase Phase { get; private set; } = PercentBattleOpponentPhase.Idle;
        public int CurrentSpotIndex => planner != null ? planner.SpotIndex : 4;
        public string OpponentName { get; private set; } = "Durant";
        public int OpponentRating { get; private set; } = PercentBattleOpponentRules.DefaultOpponentRating;
        public int ShotsTaken { get; private set; }
        public int Makes { get; private set; }

        private TrainingGymRackRushDriver driver;
        private TrainingGymShooterAnimator playerAnimator;
        private GameObject opponentRoot;
        private AvatarShotMotionController opponentMotion;
        private AvatarBodyProfile opponentProfile;
        private Transform opponentHeldBall;
        private GameObject flightBall;
        private PercentBattleOpponentPlanner planner;
        private ShotRandom random;
        private LegendRosterSpec legend;

        private double battleClock;
        private int playerSpotSeen = -1;
        private float phaseT;
        private float phaseDuration;
        private float idleClock;
        private Vector3 walkFrom;
        private Vector3 walkTo;
        private Vector3 passFrom;
        private Vector3 passTo;
        private double shootDuration;
        private bool shotFired;

        // One in-flight shot (web balls entry, analytic arc).
        private bool flightActive;
        private bool flightResolved;
        private float flightT;
        private float flightLifeT;
        private float flightSeconds;
        private Vector3 flightP0;
        private Vector3 flightVel;
        private CourtPoint flightTarget;
        private bool flightMade;
        private int flightSpotIndex;

        private void Awake()
        {
            driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            playerAnimator = FindFirstObjectByType<TrainingGymShooterAnimator>();
            ResolveLegend(opponentLegendId);
            random = new ShotRandom((uint)(DateTime.UtcNow.Ticks & 0xffffffff));
        }

        /// <summary>
        /// Future opponent-select UI (web F15, opponent-select.js) calls this; it takes
        /// effect on the next battle run. Unknown ids fall back to the default legend.
        /// </summary>
        public void SetOpponentLegend(string legendId)
        {
            if (string.IsNullOrEmpty(legendId)) return;
            opponentLegendId = legendId;
            ResolveLegend(legendId);
        }

        private void ResolveLegend(string legendId)
        {
            legend = FindLegend(legendId) ?? FindLegend("durant") ?? LegendRosterCatalog.ClassicProcedural17[0];
            OpponentName = legend.DisplayName;
            OpponentRating = legend.Rating;
        }

        private static LegendRosterSpec? FindLegend(string legendId)
        {
            foreach (var spec in LegendRosterCatalog.ClassicProcedural17)
                if (string.Equals(spec.Id, legendId, StringComparison.OrdinalIgnoreCase)) return spec;
            foreach (var spec in LegendRosterCatalog.CoverStars5)
                if (string.Equals(spec.Id, legendId, StringComparison.OrdinalIgnoreCase)) return spec;
            return null;
        }

        private void OnDisable() => EndBattle();

        private void OnDestroy()
        {
            if (driver != null && driver.Session != null)
                driver.Session.OpponentVisualDriven = false;
            if (flightBall != null) Destroy(flightBall);
            if (opponentRoot != null) Destroy(opponentRoot);
        }

        private void Update()
        {
            var session = driver != null ? driver.Session : null;
            if (session == null) return;

            bool running = !driver.IsInMenu && session.Mode == GameModeKind.PercentBattle && session.AcceptsInput;
            if (running && !IsActive) BeginBattle(session);
            else if (!running && (IsActive || (opponentRoot != null && opponentRoot.activeSelf)))
            {
                EndBattle();
                return;
            }
            if (!IsActive) return;

            // The session owns the pause; freeze every opponent timer while paused.
            if (driver.IsGameplayPaused) return;

            // Keep the numeric simulation suspended while this controller drives attempts.
            session.OpponentVisualDriven = true;
            float dt = Time.deltaTime;
            battleClock += dt;
            idleClock = (idleClock + dt * 0.35f) % 1f;

            if (session.ActiveSpotIndex != playerSpotSeen)
                RepositionForPlayer(session);

            float blend = dt > 0f ? 1f - Mathf.Exp(-18f * dt) : 1f;
            AdvancePhase(session, dt, blend);
            UpdateFlight(dt);
        }

        private void BeginBattle(RackRushSession session)
        {
            var hoop = new CourtPoint { x = TrainingGymConfig.HoopCenter.x, y = 0, z = TrainingGymConfig.HoopCenter.z };
            planner = new PercentBattleOpponentPlanner(hoop, HalfWidthMeters, NearBaselineZ, PlayMaxZ);
            planner.SetSpot(4);
            playerSpotSeen = session.ActiveSpotIndex;
            battleClock = 0;
            ShotsTaken = 0;
            Makes = 0;
            flightActive = false;
            shotFired = false;

            session.OpponentVisualDriven = true;
            SpawnOpponent();
            IsActive = true;

            // Web startOppShooter: the opponent starts standing on spot 4's arc position
            // with from == to, so the first walk completes after one short step (0.35s).
            Vector3 start = OpponentSpotGround(4);
            SetOpponentPosition(start, FaceHoopRotation(start));
            walkFrom = start;
            walkTo = start;
            phaseT = 0f;
            phaseDuration = 0.35f;
            Phase = PercentBattleOpponentPhase.Walk;
        }

        private void EndBattle()
        {
            var session = driver != null ? driver.Session : null;
            if (session != null) session.OpponentVisualDriven = false;
            IsActive = false;
            Phase = PercentBattleOpponentPhase.Idle;
            flightActive = false;
            if (flightBall != null) flightBall.SetActive(false);
            SetHeldBallVisible(false);
            if (opponentRoot != null) opponentRoot.SetActive(false);
        }

        private void SpawnOpponent()
        {
            if (opponentRoot != null)
            {
                opponentRoot.SetActive(true);
                return;
            }
            if (playerAnimator == null)
            {
                // Logic-only mode: decisions + ball still run; no visible character.
                IsVisualOnly = true;
                Debug.LogWarning("[AiBA][TT-05] No TrainingGymShooterAnimator in scene: opponent runs logic-only.");
                return;
            }

            IsVisualOnly = false;
            opponentRoot = Instantiate(playerAnimator.gameObject);
            opponentRoot.name = "PercentBattleOpponent (" + legend.Id + ")";
            var staleAnimator = opponentRoot.GetComponent<TrainingGymShooterAnimator>();
            if (staleAnimator != null) DestroyImmediate(staleAnimator);

            opponentMotion = opponentRoot.GetComponent<AvatarShotMotionController>();
            opponentProfile = opponentRoot.GetComponent<AvatarBodyProfile>();
            if (opponentMotion != null) opponentMotion.ResetPoseBlend();

            // Roster height: the clone is the same rig, scaled to the legend's height.
            float heightScale = 1f;
            if (opponentProfile != null && opponentProfile.targetHeightMeters > 0.5f)
                heightScale = legend.HeightMeters / opponentProfile.targetHeightMeters;
            opponentRoot.transform.localScale = playerAnimator.transform.localScale * heightScale;

            opponentHeldBall = opponentProfile != null ? opponentProfile.heldBall : null;
            if (opponentHeldBall == null)
            {
                var ball = new GameObject("OpponentHeldBall");
                ball.AddComponent<MeshFilter>();
                ball.AddComponent<MeshRenderer>();
                BasketballFactory.Apply(ball);
                ball.transform.localScale = Vector3.one * BasketballFactory.VisualDiameter;
                ball.transform.SetParent(opponentRoot.transform, false);
                ball.SetActive(false);
                opponentHeldBall = ball.transform;
                if (opponentProfile != null) opponentProfile.heldBall = opponentHeldBall;
            }
            opponentHeldBall.gameObject.SetActive(false);
        }

        private void SetOpponentPosition(Vector3 groundPos, Quaternion rotation)
        {
            if (opponentRoot == null) return;
            opponentRoot.transform.SetPositionAndRotation(groundPos, rotation);
        }

        private Quaternion FaceHoopRotation(Vector3 groundPos)
        {
            Vector3 toHoop = new Vector3(TrainingGymConfig.HoopCenter.x, 0f, TrainingGymConfig.HoopCenter.z) - groundPos;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.back;
            return Quaternion.LookRotation(toHoop.normalized, Vector3.up);
        }

        private Vector3 OpponentSpotGround(int spotIndex)
        {
            var spec = PercentBattleSpots.Get(spotIndex);
            var hoop = new CourtPoint { x = TrainingGymConfig.HoopCenter.x, y = 0, z = TrainingGymConfig.HoopCenter.z };
            var pos = PercentBattleOpponentRules.ArcSpotPosition(spec, hoop, HalfWidthMeters, NearBaselineZ, PlayMaxZ);
            return Separate(pos);
        }

        private Vector3 Separate(CourtPoint pos)
        {
            var playerPos = PlayerGroundPosition();
            var hoop = new CourtPoint { x = TrainingGymConfig.HoopCenter.x, y = 0, z = TrainingGymConfig.HoopCenter.z };
            var separated = PercentBattleOpponentRules.SeparateFromPlayer(pos, playerPos, hoop,
                HalfWidthMeters, NearBaselineZ, PlayMaxZ);
            return new Vector3((float)separated.x, 0f, (float)separated.z);
        }

        private CourtPoint PlayerGroundPosition()
        {
            if (playerAnimator != null)
            {
                var p = playerAnimator.transform.position;
                return new CourtPoint { x = p.x, y = 0, z = p.z };
            }
            var session = driver != null ? driver.Session : null;
            if (session != null)
            {
                var origin = PercentBattleSpots.Get(session.ActiveSpotIndex).Origin;
                return new CourtPoint { x = origin.x, y = 0, z = origin.z };
            }
            return new CourtPoint { x = 0, y = 0, z = -0.05 };
        }

        /// <summary>Web oppRepositionForPlayer: the player moved spots, re-validate our arc spot.</summary>
        private void RepositionForPlayer(RackRushSession session)
        {
            playerSpotSeen = session.ActiveSpotIndex;
            if (planner == null) return;
            Vector3 safe = OpponentSpotGround(planner.SpotIndex);
            Vector3 current = opponentRoot != null ? opponentRoot.transform.position : safe;
            current.y = 0f;
            if (Vector3.Distance(current, safe) < 0.08f) return;
            CancelPass();
            if (Phase == PercentBattleOpponentPhase.Load) SetHeldBallVisible(false);
            shotFired = false;
            walkFrom = current;
            walkTo = safe;
            phaseT = 0f;
            phaseDuration = (float)PercentBattleOpponentRules.WalkDurationSeconds(Vector3.Distance(current, safe));
            Phase = PercentBattleOpponentPhase.Walk;
        }

        private void AdvancePhase(RackRushSession session, float dt, float blend)
        {
            if (planner == null) return;
            phaseT += dt;
            Vector3 groundPos = opponentRoot != null ? opponentRoot.transform.position : OpponentSpotGround(planner.SpotIndex);
            groundPos.y = 0f;
            Quaternion facing = FaceHoopRotation(groundPos);

            switch (Phase)
            {
                case PercentBattleOpponentPhase.Walk:
                {
                    float duration = Mathf.Max(phaseDuration, 0.01f);
                    float k = Mathf.Clamp01(phaseT / duration);
                    Vector3 pos = Vector3.Lerp(walkFrom, walkTo, k);
                    SetOpponentPosition(pos, FaceHoopRotation(pos));
                    Pose(AvatarShotPhase.Catch, idleClock, pos, FaceHoopRotation(pos), 1f);
                    if (k >= 1f) BeginPass(session);
                    break;
                }
                case PercentBattleOpponentPhase.Receive:
                {
                    float duration = Mathf.Max(phaseDuration, 0.01f);
                    float k = Mathf.Clamp01(phaseT / duration);
                    EnsureFlightBall();
                    flightBall.SetActive(true);
                    Vector3 p = Vector3.Lerp(passFrom, passTo, k);
                    p.y += Mathf.Sin(k * Mathf.PI) * (float)PercentBattleOpponentRules.PassArcHeightMeters;
                    flightBall.transform.position = p;
                    flightBall.transform.Rotate(Vector3.right, -dt * 10f * Mathf.Rad2Deg, Space.World);
                    Pose(AvatarShotPhase.Catch, idleClock, groundPos, facing, blend);
                    if (k >= 1f) BeginLoad(session);
                    break;
                }
                case PercentBattleOpponentPhase.Load:
                {
                    // Web load: phase = min(1.05, t/shootDur*1.05); fire at phase >= 1.02.
                    double phase01 = Math.Min(1.05, phaseT / shootDuration * 1.05);
                    Pose(AvatarShotPhase.Charge, (float)phase01, groundPos, facing, blend);
                    if (phase01 >= 1.02 && !shotFired)
                    {
                        shotFired = true;
                        Fire(session);
                    }
                    break;
                }
                case PercentBattleOpponentPhase.Land:
                {
                    double airDur = PercentBattleOpponentRules.AirDurationSeconds;
                    double total = airDur + PercentBattleOpponentRules.LandDurationSeconds;
                    if (phaseT < airDur)
                        Pose(AvatarShotPhase.FollowThrough, (float)(phaseT / airDur), groundPos, facing, blend);
                    else
                        Pose(AvatarShotPhase.Land, (float)((phaseT - airDur) / PercentBattleOpponentRules.LandDurationSeconds), groundPos, facing, blend);
                    if (phaseT >= total)
                    {
                        planner.MarkSpotUse(planner.SpotIndex, battleClock);
                        phaseT = 0f;
                        phaseDuration = (float)PercentBattleOpponentRules.CoolDurationSeconds(OpponentRating, planner.ForceMove, random);
                        Phase = PercentBattleOpponentPhase.Cool;
                    }
                    break;
                }
                case PercentBattleOpponentPhase.Cool:
                {
                    Pose(AvatarShotPhase.Catch, idleClock, groundPos, facing, blend);
                    if (phaseT < phaseDuration) break;
                    if (!planner.ForceMove && planner.IsSpotReady(planner.SpotIndex, battleClock) &&
                        planner.SpotShots(planner.SpotIndex) < PercentBattleOpponentRules.SpotQuota(planner.SpotIndex))
                    {
                        BeginPass(session);
                    }
                    else
                    {
                        int next = planner.PickSpot(battleClock, session.LevelScore, session.OpponentScore,
                            session.SuperChanceOpen, random);
                        if (next < 0)
                        {
                            // No spot ready (web: cool + OPP_SPOT_EMPTY_WAIT, forceMove stays set).
                            planner.ForceReposition();
                            phaseT = 0f;
                            phaseDuration = (float)PercentBattleOpponentRules.EmptyWaitSeconds;
                        }
                        else
                        {
                            planner.SetSpot(next);
                            Vector3 to = OpponentSpotGround(next);
                            Vector3 from = opponentRoot != null ? opponentRoot.transform.position : to;
                            from.y = 0f;
                            walkFrom = from;
                            walkTo = to;
                            phaseT = 0f;
                            phaseDuration = (float)PercentBattleOpponentRules.WalkDurationSeconds(Vector3.Distance(from, to));
                            Phase = PercentBattleOpponentPhase.Walk;
                        }
                    }
                    break;
                }
            }
        }

        private void BeginPass(RackRushSession session)
        {
            if (planner == null) return;
            int spotIndex = planner.SpotIndex;
            var spec = PercentBattleSpots.Get(spotIndex);

            // Web oppBeginPass: a super spot with no stock left is skipped, never shot.
            if (spec.IsSuper && !session.TryClaimOpponentSuperChance())
            {
                planner.ForceReposition();
                int next = planner.PickSpot(battleClock, session.LevelScore, session.OpponentScore,
                    session.SuperChanceOpen, random);
                if (next < 0)
                {
                    phaseT = 0f;
                    phaseDuration = (float)PercentBattleOpponentRules.EmptyWaitSeconds;
                    Phase = PercentBattleOpponentPhase.Cool;
                    return;
                }
                planner.SetSpot(next);
                Vector3 to = OpponentSpotGround(next);
                Vector3 from = opponentRoot != null ? opponentRoot.transform.position : to;
                from.y = 0f;
                walkFrom = from;
                walkTo = to;
                phaseT = 0f;
                phaseDuration = (float)PercentBattleOpponentRules.WalkDurationSeconds(Vector3.Distance(from, to));
                Phase = PercentBattleOpponentPhase.Walk;
                return;
            }

            // Pass ball: from a sideline origin (no dedicated passer character yet — the
            // web's oppPasser is a follow-up for Codex/AGY) to the opponent's hands.
            Vector3 groundPos = opponentRoot != null ? opponentRoot.transform.position : OpponentSpotGround(spotIndex);
            groundPos.y = 0f;
            Vector3 toHoop = new Vector3(TrainingGymConfig.HoopCenter.x, 0f, TrainingGymConfig.HoopCenter.z) - groundPos;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.back;
            toHoop.Normalize();
            Vector3 right = Vector3.Cross(toHoop, Vector3.up);
            passFrom = groundPos - toHoop * 1.0f + right * 1.6f;
            passFrom.y = (float)PercentBattleOpponentRules.PassReleaseHeightMeters;
            passTo = groundPos;
            passTo.y = (float)PercentBattleOpponentRules.PassCatchHeightMeters;
            phaseT = 0f;
            phaseDuration = (float)PercentBattleOpponentRules.PassDurationSeconds(Vector3.Distance(passFrom, passTo));
            Phase = PercentBattleOpponentPhase.Receive;
        }

        private void BeginLoad(RackRushSession session)
        {
            if (flightBall != null) flightBall.SetActive(false);
            SetHeldBallVisible(true);
            double diffAi = PercentBattleOpponentRules.DifficultyAi(driver.Difficulty);
            shootDuration = PercentBattleOpponentRules.ShootDurationSeconds(diffAi, legend.ShotProfile.Speed);
            shotFired = false;
            phaseT = 0f;
            Phase = PercentBattleOpponentPhase.Load;
        }

        private void Fire(RackRushSession session)
        {
            int spotIndex = planner.SpotIndex;
            var spec = PercentBattleSpots.Get(spotIndex);
            var hoop = new CourtPoint { x = TrainingGymConfig.HoopCenter.x, y = TrainingGymConfig.HoopCenter.y, z = TrainingGymConfig.HoopCenter.z };

            Vector3 start;
            if (opponentHeldBall != null && opponentHeldBall.gameObject.activeSelf)
                start = opponentHeldBall.position;
            else
            {
                Vector3 groundPos = opponentRoot != null ? opponentRoot.transform.position : OpponentSpotGround(spotIndex);
                Vector3 toHoop = new Vector3(0f, 0f, -8.0f) - groundPos;
                toHoop.y = 0f;
                if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.back;
                start = groundPos + Vector3.up * 2.05f + toHoop.normalized * 0.3f;
            }
            var startPoint = new CourtPoint { x = start.x, y = start.y, z = start.z };

            double distance = Math.Sqrt(
                (hoop.x - startPoint.x) * (hoop.x - startPoint.x) +
                (hoop.z - startPoint.z) * (hoop.z - startPoint.z));
            double diffAi = PercentBattleOpponentRules.DifficultyAi(driver.Difficulty);
            double prob = PercentBattleOpponentRules.AiProbability(OpponentRating, diffAi);
            flightMade = random.Roll() < PercentBattleOpponentRules.MakeChance(prob, spec.IsSuper);
            flightTarget = PercentBattleOpponentRules.AimTarget(hoop, startPoint, flightMade, random);
            flightSeconds = (float)PercentBattleOpponentRules.FlightSeconds(distance, legend.ShotProfile.Arc, spec.IsDeep);
            var velocity = PercentBattleOpponentRules.BallisticVelocity(startPoint, flightTarget, flightSeconds);

            SetHeldBallVisible(false);
            EnsureFlightBall();
            flightBall.SetActive(true);
            flightBall.transform.position = start;
            flightP0 = start;
            flightVel = new Vector3((float)velocity.x, (float)velocity.y, (float)velocity.z);
            flightT = 0f;
            flightLifeT = 0f;
            flightActive = true;
            flightResolved = false;
            flightSpotIndex = spotIndex;

            phaseT = 0f;
            Phase = PercentBattleOpponentPhase.Land;
        }

        private void UpdateFlight(float dt)
        {
            if (!flightActive || flightBall == null) return;
            flightT += dt;
            flightLifeT += dt;
            float t = flightT;
            Vector3 pos = flightP0 + flightVel * t + Vector3.up * (float)(-0.5 * PercentBattleOpponentRules.GravityMetersPerSecondSquared * t * t);

            if (!flightResolved && flightT >= flightSeconds)
            {
                flightResolved = true;
                ResolveShot();
            }

            if (flightResolved)
            {
                if (flightMade)
                {
                    // Through the net: keep falling a beat, then hide.
                    if (flightT >= flightSeconds + 0.3f)
                    {
                        flightActive = false;
                        flightBall.SetActive(false);
                        return;
                    }
                }
                else
                {
                    // Missed: bounce on the floor until the web's 1.6s ball life ends
                    // (life is measured from the release, not from the last bounce).
                    if (pos.y < (float)BallRestRadiusMeters)
                    {
                        pos.y = (float)BallRestRadiusMeters;
                        flightVel = new Vector3(flightVel.x * 0.78f, -flightVel.y * 0.45f, flightVel.z * 0.78f);
                        flightP0 = pos;
                        flightT = 0f;
                        // Re-anchor the analytic arc at the bounce point.
                        flightVel.y = Math.Max(flightVel.y, 0.5f);
                    }
                    if (flightLifeT >= FlightBallLifeSeconds)
                    {
                        flightActive = false;
                        flightBall.SetActive(false);
                        return;
                    }
                }
            }

            flightBall.transform.position = pos;
        }

        private void ResolveShot()
        {
            var session = driver != null ? driver.Session : null;
            if (session == null) return;
            int spotIndex = flightSpotIndex;
            int points = PercentBattleSpots.Get(spotIndex).Points;
            ShotsTaken++;
            if (flightMade) Makes++;
            session.ReportOpponentShotResult(spotIndex, flightMade);
            OpponentShotResolved?.Invoke(spotIndex, flightMade, flightMade ? points : 0);
        }

        private void CancelPass()
        {
            if (Phase == PercentBattleOpponentPhase.Receive && flightBall != null)
                flightBall.SetActive(false);
        }

        private void EnsureFlightBall()
        {
            if (flightBall != null) return;
            flightBall = new GameObject("PercentBattleOpponentFlightBall");
            flightBall.AddComponent<MeshFilter>();
            flightBall.AddComponent<MeshRenderer>();
            BasketballFactory.Apply(flightBall);
            flightBall.transform.localScale = Vector3.one * BasketballFactory.VisualDiameter;
            flightBall.SetActive(false);
        }

        private void SetHeldBallVisible(bool visible)
        {
            if (opponentHeldBall != null) opponentHeldBall.gameObject.SetActive(visible);
        }

        private void Pose(AvatarShotPhase phase, float progress, Vector3 groundPos, Quaternion rotation, float blend)
        {
            if (opponentMotion == null) return;
            // The motion controller positions the held ball at the palm itself; we only
            // own its visibility, so always pass controlBallVisibility: false.
            opponentMotion.EvaluatePhase(phase, progress, groundPos, rotation, false, blend);
        }
    }
}
