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

        public RackRushSession Session => session;
        public bool IsInMenu { get; private set; } = true;
        public bool IsResultVisible => !IsInMenu && session.Current.phase == RackRushPhase.Finished;

        private void Awake()
        {
            commands = GetComponent<RackRushCommandAdapter>();
            presenter = GetComponent<RackRushScenePresenter>();

            // The frozen indoor Classic sample at the top of the key uses Curry on Normal.
            var origin = new CourtPoint { y = 2.52, z = -.37 };
            var seconds = (.78 + (origin.z - TrainingGymConfig.HoopCenter.z) * .062) * 1.10;
            var shot = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);
            session = new RackRushSession(shot, ShotDifficulty.Normal, seed);
            session.SnapshotPublished += HandleSnapshot;
            session.NoticePublished += HandleNotice;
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
            session.Leave();
            IsInMenu = true;
            if (commands != null) commands.SyncClockTick(0, false, false);
            if (presenter != null) SyncBalls();
        }

        private void Update() => Advance(Time.deltaTime);

        public void StartInteractiveRun() => commands.RequestStart(presenter.ActiveRunId + 1);

        public void RetryInteractiveRun()
        {
            if (session.Current.runId == 0) StartInteractiveRun();
            else commands.RequestRetry(presenter.ActiveRunId + 1);
        }

        public void QuitToMenu()
        {
            session.Leave();
            IsInMenu = true;
            commands.SyncClockTick(session.Current.tick, false, false);
            SyncBalls();
        }

        public void Advance(double elapsedSeconds)
        {
            if (IsInMenu || IsResultVisible) return;
            session.Advance(elapsedSeconds);
            SyncBalls();
        }

        private void HandleCommand(RackRushCommand command)
        {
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

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId > presenter.ActiveRunId)
                presenter.BeginRun(snapshot.runId, ClassicRackRush.TicksPerSecond);
            presenter.TryApplySnapshot(snapshot);
            commands.SyncClockTick(snapshot.tick, session.AcceptsInput, snapshot.paused);
        }

        private void HandleNotice(RackRushNotice notice) => presenter.TryApplyNotice(notice);

        private void SyncBalls()
        {
            var flight = presenter.FlightBallTransform;
            if (flight != null)
            {
                flight.gameObject.SetActive(session.BallInFlight);
                if (session.BallInFlight)
                    flight.position = RackRushScenePresenter.ToVector3(session.Current.ballPosition);
            }
            if (heldBallVisual != null) heldBallVisual.SetActive(session.HasHeldBall);
        }
    }
}
