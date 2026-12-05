using System.Collections.Generic;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Bootstrap
{
    /// <summary>Connects one live Rack Rush session to the existing TrainingGym scene components.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RackRushCommandAdapter), typeof(RackRushScenePresenter))]
    public sealed class TrainingGymRackRushDriver : MonoBehaviour
    {
        [SerializeField] private GameObject heldBallVisual;
        [SerializeField] private uint seed = 2024;

        private RackRushCommandAdapter commands;
        private RackRushScenePresenter presenter;
        private RackRushSession session;
        private ContestTournamentSession contestTournament;
        private long handledContestRunId = -1;
        private string activeContestPlayerId = "curry";
        private ILastShotLiveController lastShotController;
        private bool lastShotPaused;
        private string runRecordKey;
        private bool resultSaved;
        private int startTick;
        private int? priorSleepTimeout;
        public SubmissionReceipt LastSyncReceipt { get; private set; }
        public void RetryScoreSync()
        {
            if (IsResultVisible && !resultSaved) SaveResult(session.Current);
            else LastSyncReceipt = PersistenceLeaderboardBridge.Current.RetryPending();
            GetComponent<SandboxScoreSync>()?.RetryNow();
        }
        private readonly List<RackRushFlightPose> flightPoses = new();
        private MaterialPropertyBlock deepBallTint;
        private readonly List<Transform> extraFlightBalls = new();
        private readonly Dictionary<int, Vector3> releaseOffsets = new();
        private readonly HotHandAndHeroMoments hotHand = new();
        private string heroBannerText = string.Empty;
        private float heroBannerRemaining;

        public RackRushSession Session => session;
        public ContestTournamentSession ContestTournament => contestTournament;
        public void SetContestPlayerId(string playerId)
        {
            if (!string.IsNullOrWhiteSpace(playerId)) activeContestPlayerId = playerId;
        }
        public ILastShotLiveController LastShotController => lastShotController;
        public HotHandAndHeroMoments HotHand => hotHand;
        public string HeroBannerText => heroBannerRemaining > 0f ? heroBannerText : string.Empty;
        public GameModeKind SelectedMode => session != null ? session.Mode : GameModeKind.RackRushClassic;
        public bool IsInMenu { get; private set; } = true;
        public bool IsLastShotPaused => lastShotPaused;
        public bool IsGameplayPaused => SelectedMode == GameModeKind.LastShot ? lastShotPaused : session != null && session.Current.paused;
        public bool CanAcceptMotionInput => !IsInMenu && !IsResultVisible && !IsGameplayPaused &&
            (SelectedMode == GameModeKind.LastShot ? lastShotController != null && lastShotController.IsActive : session != null && session.AcceptsInput);
        public bool CanCaptureReplayCamera => SelectedMode != GameModeKind.LastShot && CanAcceptMotionInput;
        public bool IsResultVisible => !IsInMenu && (SelectedMode == GameModeKind.LastShot
            ? lastShotController != null && lastShotController.IsFinished
            : session != null && session.Current.phase == RackRushPhase.Finished);

        public void SelectMode(GameModeKind mode)
        {
            if (session == null || !IsInMenu) return;
            session.SetMode(mode);
            SyncBalls();
        }

        public void CyclePracticeSpot()
        {
            if (session == null) return;
            if (session.Mode == GameModeKind.FreePractice)
            {
                session.SetPracticeSpot(session.ActiveSpotIndex + 1);
                return;
            }
            if (session.Mode == GameModeKind.PercentBattle)
            {
                for (int step = 1; step <= 7; step++)
                {
                    if (session.TrySetBattleSpot((session.ActiveSpotIndex + step) % 7))
                        break;
                }
            }
        }

        public void JumpToHalfcourtSuperSpot()
        {
            if (session == null || session.Mode != GameModeKind.PercentBattle) return;
            session.TryJumpToSuperSpot();
        }

        private void Awake()
        {
            commands = GetComponent<RackRushCommandAdapter>();
            presenter = GetComponent<RackRushScenePresenter>();
            lastShotController = FindLastShotController();

            // The frozen indoor Classic sample at the top of the key uses Curry on Normal.
            var origin = new CourtPoint { y = 2.52, z = -.37 };
            var seconds = (.78 + (origin.z - TrainingGymConfig.HoopCenter.z) * .062) * 1.10;
            var shot = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);
            session = new RackRushSession(shot, ShotDifficulty.Normal, seed);
            session.SnapshotPublished += HandleSnapshot;
            session.NoticePublished += HandleNotice;
            var endpoint = PersistenceLeaderboardBridge.LocalWorkerUrl;
            if (endpoint != null && PersistenceLeaderboardBridge.Current is LocalSandboxPersistenceStore local)
                gameObject.AddComponent<SandboxScoreSync>().Initialize(local, endpoint);
        }

        private void OnEnable()
        {
            var sampleDriver = GetComponent<RackRushSampleSessionDriver>();
            if (sampleDriver != null) sampleDriver.enabled = false;
            var replayer = GetComponent<RackRushSampleReplayer>();
            if (replayer != null) replayer.enabled = false;
            commands.CommandEmitted += HandleCommand;
            commands.SyncClockTick(0, false, false);
            SyncBalls();
        }

        private void OnDisable()
        {
            if (commands != null) commands.CommandEmitted -= HandleCommand;
            RestoreSleepTimeout();
            if (lastShotController != null) lastShotController.StopAndClear();
            session.Leave();
            IsInMenu = true;
            if (commands != null) commands.SyncClockTick(0, false, false);
            if (presenter != null) SyncBalls();
        }

        private void OnDestroy()
        {
            foreach (var flight in extraFlightBalls)
                if (flight != null) Destroy(flight.gameObject);
        }

        private void Update() => Advance(Time.deltaTime);

        public void StartInteractiveRun()
        {
            if (SelectedMode == GameModeKind.ThreePointContest)
                StartNewContestTournament();
            else
                commands.RequestStart(presenter.ActiveRunId + 1);
        }

        public void StartNewContestTournament()
        {
            if (session == null || session.Mode != GameModeKind.ThreePointContest) return;
            contestTournament = new ContestTournamentSession(seed ^ (uint)(presenter.ActiveRunId + 1), ShotDifficulty.Normal);
            contestTournament.Start(activeContestPlayerId);
            handledContestRunId = -1;
            session.ConfigureContestTieBreak(false);
            if (session.Current.runId == 0) commands.RequestStart(presenter.ActiveRunId + 1);
            else commands.RequestRetry(presenter.ActiveRunId + 1);
        }

        public bool AdvanceContestTournament()
        {
            if (contestTournament == null || !contestTournament.AdvanceToNextRound()) return false;
            session.ConfigureContestTieBreak(contestTournament.IsTieBreakRound, contestTournament.TiebreakDeepSpotIndex);
            handledContestRunId = -1;
            commands.RequestRetry(presenter.ActiveRunId + 1);
            return true;
        }

        public void RetryInteractiveRun()
        {
            if (SelectedMode == GameModeKind.LastShot)
            {
                lastShotController ??= FindLastShotController();
                if (lastShotController == null) return;
                lastShotController.BeginPractice(lastShotController.ChallengeIndex);
                lastShotPaused = false;
                IsInMenu = false;
                commands.SyncClockTick(commands.CurrentTick, true, false);
                return;
            }
            if (session.Current.runId == 0) StartInteractiveRun();
            else commands.RequestRetry(presenter.ActiveRunId + 1);
        }

        public void QuitToMenu()
        {
            RestoreSleepTimeout();
            lastShotController?.StopAndClear();
            lastShotPaused = false;
            session.Leave();
            IsInMenu = true;
            commands.SyncClockTick(session.Current.tick, false, false);
            SyncBalls();
        }

        public void Advance(double elapsedSeconds)
        {
            if (heroBannerRemaining > 0f)
                heroBannerRemaining = Mathf.Max(0f, heroBannerRemaining - (float)elapsedSeconds);
            if (SelectedMode == GameModeKind.LastShot)
            {
                if (IsResultVisible)
                {
                    RestoreSleepTimeout();
                    commands.SyncClockTick(commands.CurrentTick, false, false);
                }
                return; // LastShotLiveController advances its own rules clock.
            }
            if (IsInMenu || IsResultVisible) return;
            session.Advance(elapsedSeconds);
            SyncBalls();
        }

        private void HandleCommand(RackRushCommand command)
        {
            if (SelectedMode == GameModeKind.LastShot)
            {
                lastShotController ??= FindLastShotController();
                if (lastShotController == null)
                {
                    commands.SyncClockTick(command.tick, false, false);
                    return;
                }
                switch (command.kind)
                {
                    case RackRushInput.Start:
                        if (!lastShotController.IsActive) lastShotController.BeginDailyChallenge();
                        IsInMenu = false;
                        lastShotPaused = false;
                        break;
                    case RackRushInput.Retry:
                        lastShotController.BeginPractice(lastShotController.ChallengeIndex);
                        IsInMenu = false;
                        lastShotPaused = false;
                        break;
                    case RackRushInput.BeginCharge:
                        lastShotController.OnChargePressed();
                        if ((lastShotController.Phase != LastShotPhase.CatchAndShoot &&
                             lastShotController.Phase != LastShotPhase.FreeThrowReady) || !IsLastShotCharging())
                            commands.RequestCancelCharge();
                        break;
                    case RackRushInput.Release:
                        lastShotController.OnChargeReleased();
                        break;
                    case RackRushInput.CancelCharge:
                        lastShotController.OnChargeCancelled();
                        break;
                    case RackRushInput.Pause:
                        lastShotController.OnChargeCancelled();
                        lastShotController.SetPaused(true);
                        lastShotPaused = true;
                        break;
                    case RackRushInput.Resume:
                        lastShotController.SetPaused(false);
                        lastShotPaused = false;
                        break;
                }
                commands.SyncClockTick(command.tick, !IsInMenu && !lastShotController.IsFinished, lastShotPaused);
                return;
            }
            if (session.TryApply(command))
            {
                IsInMenu = false;
                SyncBalls();
            }
            else if (command.kind == RackRushInput.BeginCharge)
            {
                // Make the next press eligible after a press that arrived before a ball was ready.
                commands.RequestCancelCharge();
            }
        }

        private bool IsLastShotCharging() => lastShotController != null && lastShotController.IsCharging;

        private static ILastShotLiveController FindLastShotController()
        {
            foreach (var component in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (component is ILastShotLiveController controller) return controller;
            return null;
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId > presenter.ActiveRunId)
            {
                releaseOffsets.Clear();
                hotHand.Reset();
                heroBannerText = string.Empty;
                heroBannerRemaining = 0f;
                runRecordKey = System.Guid.NewGuid().ToString("N");
                startTick = snapshot.tick;
                resultSaved = false;
#if UNITY_IOS && !UNITY_EDITOR
                priorSleepTimeout ??= Screen.sleepTimeout;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
                LastSyncReceipt = default;
                presenter.BeginRun(snapshot.runId, ClassicRackRush.TicksPerSecond);
            }
            presenter.TryApplySnapshot(snapshot);
            commands.SyncClockTick(snapshot.tick, session.AcceptsInput, snapshot.paused);
            if (snapshot.phase == RackRushPhase.Finished)
            {
                if (session.Mode == GameModeKind.ThreePointContest && contestTournament != null && handledContestRunId != snapshot.runId)
                {
                    handledContestRunId = snapshot.runId;
                    contestTournament.CompleteRound(snapshot.totalScore);
                }
                IosHapticsBridge.Trigger(HapticCueKind.BuzzerRumble);
                RestoreSleepTimeout();
                if (!resultSaved) SaveResult(snapshot);
            }
        }

        private void RestoreSleepTimeout()
        {
            if (!priorSleepTimeout.HasValue) return;
            Screen.sleepTimeout = priorSleepTimeout.Value;
            priorSleepTimeout = null;
        }

        private void SaveResult(RackRushSnapshot snapshot)
        {
            var persistence = PersistenceLeaderboardBridge.Current;
            LastSyncReceipt = persistence.SubmitRun(new RunRecordSubmission
            {
                schemaVersion = LocalSandboxPersistenceStore.CurrentSchemaVersion,
                runId = snapshot.runId,
                modeId = "rack_rush_classic",
                levelReached = snapshot.level,
                totalScore = snapshot.totalScore,
                makes = session.Makes,
                attempts = session.Attempts,
                elapsedMs = (int)((snapshot.tick - startTick) * 1000L / ClassicRackRush.TicksPerSecond),
                control = commands.CurrentRunUsedMotion ? "vision" : "touch",
                isTestBuild = persistence.IsTestBuild,
                targetEnvironment = persistence.ActiveEnvironment,
                idempotencyKey = runRecordKey
            });
            resultSaved = LastSyncReceipt.state != SubmissionSyncState.Failed;
            GetComponent<SandboxScoreSync>()?.RetryNow();
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.BallReleased)
            {
                IosHapticsBridge.Trigger(HapticCueKind.ReleaseSnap);
                if (heldBallVisual != null)
                    releaseOffsets[notice.shotId] = heldBallVisual.transform.position -
                        RackRushScenePresenter.ToVector3(notice.ballPosition);
            }
            else if (notice.kind == RackRushEvent.ShotResolved)
            {
                if (notice.points > 0)
                {
                    bool isMoney = notice.points >= 2 && session.Mode == GameModeKind.ThreePointContest;
                    bool isSuper10 = notice.points >= 10;
                    var hero = hotHand.RecordShot(true, isMoney, isSuper10);
                    if (hero != HeroMomentKind.None && !string.IsNullOrEmpty(hotHand.LastLocalizationKey))
                    {
                        heroBannerText = AiBALocalization.T(hotHand.LastLocalizationKey);
                        heroBannerRemaining = 2.4f;
                        IosHapticsBridge.Trigger(HapticCueKind.HeroCelebration);
                    }
                    else
                    {
                        IosHapticsBridge.Trigger(HapticCueKind.SwishSuccess);
                    }
                }
                else
                {
                    hotHand.RecordShot(false);
                    IosHapticsBridge.Trigger(HapticCueKind.RimClang);
                }
            }
            presenter.TryApplyNotice(notice);
        }

        private void SyncContestBallTint(GameObject ball, bool deep)
        {
            var renderer = ball.GetComponent<Renderer>();
            if (renderer == null) return;
            if (!deep)
            {
                if (renderer.HasPropertyBlock()) renderer.SetPropertyBlock(null);
                return;
            }

            if (deepBallTint == null)
            {
                deepBallTint = new MaterialPropertyBlock();
                var green = new Color(.40f, .88f, .54f);
                deepBallTint.SetColor("_Color", green);
                deepBallTint.SetColor("_BaseColor", green);
            }
            renderer.SetPropertyBlock(deepBallTint);
        }

        private void SyncBalls()
        {
            if (heldBallVisual != null)
            {
                heldBallVisual.SetActive(session.HasHeldBall || session.ReleasePending);
                SyncContestBallTint(heldBallVisual, session.IsContestDeepShot);
            }

            var template = presenter.FlightBallTransform;
            if (template == null) return;
            session.CopyFlightPoses(flightPoses);
            template.gameObject.SetActive(flightPoses.Count != 0);

            for (var i = 0; i < flightPoses.Count; i++)
            {
                if (i > extraFlightBalls.Count)
                {
                    var extra = Instantiate(template, template.parent);
                    extra.name = $"RackRushFlight{i + 1}";
                    extraFlightBalls.Add(extra);
                }

                var pose = flightPoses[i];
                var flight = i == 0 ? template : extraFlightBalls[i - 1];
                var position = RackRushScenePresenter.ToVector3(pose.Position);
                if (releaseOffsets.TryGetValue(pose.ShotId, out var offset))
                {
                    // Match the frozen web flight. Only the rendered ball starts at the hand.
                    var fadeSeconds = Mathf.Clamp((float)pose.ApproachSeconds * 0.4f, 0.25f, 0.5f);
                    var progress = Mathf.Clamp01((float)pose.AgeSeconds / fadeSeconds);
                    position += offset * (1 - Mathf.SmoothStep(0, 1, progress));
                    if (progress >= 1) releaseOffsets.Remove(pose.ShotId);
                }
                flight.position = position;
                SyncContestBallTint(flight.gameObject, session.Mode == GameModeKind.ThreePointContest &&
                    ClassicRackRush.IsContestDeepBall(pose.ShotId));
                flight.gameObject.SetActive(true);
            }

            for (var i = Mathf.Max(0, flightPoses.Count - 1); i < extraFlightBalls.Count; i++)
                extraFlightBalls[i].gameObject.SetActive(false);
            if (flightPoses.Count == 0) releaseOffsets.Clear();
        }
    }
}
