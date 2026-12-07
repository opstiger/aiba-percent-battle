using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-04 wired · Exclusive TrainingGym hook for <see cref="BallStreakTrailController"/>.
    /// Subscribes to <see cref="TrainingGymRackRushDriver"/> RackRush notices and binds the
    /// live <see cref="RackRushScenePresenter.FlightBallTransform"/> so streak ≥ 3 flights
    /// carry the rainbow fire trail. Does NOT touch ShotStreakVfxController / IndoorArenaAtmosphere
    /// (rim burst stays AGY). Auto-mounts via RuntimeInitialize when a live driver exists.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallStreakTrailGymHook : MonoBehaviour
    {
        private TrainingGymRackRushDriver liveDriver;
        private RackRushScenePresenter presenter;
        private BallStreakTrailController trail;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private RackRushSession subscribedSession;
        private long lastRunId = -1;
        private bool lastPaused = true;
        private Transform lastAttached;

        public BallStreakTrailController Trail => trail;
        public bool HasLiveDriver => liveDriver != null;
        /// <summary>Ball currently attached for trail emit; null after Reset / before first release.</summary>
        public Transform CurrentFlightBall => lastAttached;
        /// <summary>Presenter flight-ball template (may exist while not attached).</summary>
        public Transform PresenterFlightBall => presenter != null ? presenter.FlightBallTransform : null;
        public bool IsNoticeSubscribed => noticeSubscribed;

        /// <summary>
        /// After scene load: if a TrainingGym driver exists and no hook yet, mount on the driver GO.
        /// Keeps wiring exclusive (no shared-file edit).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<BallStreakTrailGymHook>() != null) return;
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            driver.gameObject.AddComponent<BallStreakTrailGymHook>();
        }

        private void Awake()
        {
            EnsureTrail();
            ResolveDriver();
        }

        private void OnEnable()
        {
            ResolveDriver();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveDriver();
            TrySubscribe();
            SyncPause();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void LateUpdate()
        {
            if (liveDriver == null) ResolveDriver();
            TrySubscribe();
            SyncPause();
            KeepFlightBallAttached();
        }

        /// <summary>Ensure the exclusive trail controller lives on this host.</summary>
        public BallStreakTrailController EnsureTrail()
        {
            if (trail == null)
                trail = GetComponent<BallStreakTrailController>() ?? gameObject.AddComponent<BallStreakTrailController>();
            return trail;
        }

        /// <summary>Same path as RackRushEvent.BallReleased — attach to the live flight ball.</summary>
        public void ApplyAttachToFlightBall(Transform flightBall)
        {
            EnsureTrail();
            if (flightBall == null) return;
            trail.AttachToBall(flightBall);
            lastAttached = flightBall;
        }

        /// <summary>Same path as ShotResolved make — push HotHand / session streak into the trail.</summary>
        public void ApplyStreakFromMake(int streakAfterMake)
        {
            EnsureTrail();
            trail.SetStreak(Mathf.Max(0, streakAfterMake));
        }

        /// <summary>Same path as ShotResolved miss.</summary>
        public void ApplyMiss()
        {
            EnsureTrail();
            trail.SetStreak(0);
        }

        /// <summary>PIT-02 pause mirror (never Time.timeScale).</summary>
        public void ApplyPause(bool paused)
        {
            EnsureTrail();
            trail.SetPaused(paused);
            lastPaused = paused;
        }

        /// <summary>Venue switch / restart / quit-to-menu.</summary>
        public void ApplyReset()
        {
            EnsureTrail();
            trail.ResetOnSwitch();
            lastAttached = null;
            lastRunId = -1;
        }

        private void ResolveDriver()
        {
            if (liveDriver == null)
                liveDriver = GetComponent<TrainingGymRackRushDriver>() ?? FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (liveDriver == null) return;
            if (presenter == null)
                presenter = liveDriver.GetComponent<RackRushScenePresenter>() ?? FindFirstObjectByType<RackRushScenePresenter>();
        }

        private void TrySubscribe()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            // SetDifficulty rebuilds RackRushSession — rebind when the instance changes.
            if (subscribedSession != null && !ReferenceEquals(subscribedSession, liveDriver.Session))
                Unsubscribe();
            if (!noticeSubscribed)
            {
                liveDriver.Session.NoticePublished += HandleNotice;
                noticeSubscribed = true;
            }
            if (!snapshotSubscribed)
            {
                liveDriver.Session.SnapshotPublished += HandleSnapshot;
                snapshotSubscribed = true;
            }
            subscribedSession = liveDriver.Session;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null)
            {
                if (noticeSubscribed) subscribedSession.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) subscribedSession.SnapshotPublished -= HandleSnapshot;
            }
            else if (liveDriver != null && liveDriver.Session != null)
            {
                if (noticeSubscribed) liveDriver.Session.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) liveDriver.Session.SnapshotPublished -= HandleSnapshot;
            }
            noticeSubscribed = false;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            EnsureTrail();
            if (notice.kind == RackRushEvent.BallReleased)
            {
                // Prefer presenter flight ball (driver SyncBalls updates it each Advance).
                Transform flight = presenter != null ? presenter.FlightBallTransform : null;
                if (flight == null && liveDriver != null)
                {
                    var p = liveDriver.GetComponent<RackRushScenePresenter>();
                    if (p != null) flight = p.FlightBallTransform;
                }
                ApplyAttachToFlightBall(flight);
                // Carry prior HotHand streak into this flight (gate ≥3 shows trail mid-air).
                if (liveDriver != null)
                    trail.SetStreak(liveDriver.HotHand.CurrentStreak);
            }
            else if (notice.kind == RackRushEvent.ShotResolved)
            {
                // Driver HandleNotice already updated HotHand before later subscribers run
                // (we subscribe in Start/OnEnable after driver Awake).
                bool made = notice.made || notice.points > 0;
                if (made)
                {
                    int streak = liveDriver != null ? liveDriver.HotHand.CurrentStreak : 0;
                    if (streak <= 0 && notice.points > 0) streak = 1; // defensive
                    ApplyStreakFromMake(streak);
                }
                else
                {
                    ApplyMiss();
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ApplyReset();
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0)
                    ApplyReset();
                lastRunId = snapshot.runId;
            }
        }

        private void SyncPause()
        {
            // Without a live driver (editor proxy / unit smoke) leave pause under ApplyPause control.
            if (liveDriver == null) return;
            EnsureTrail();
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused)
                ApplyPause(paused);
        }

        private void KeepFlightBallAttached()
        {
            if (liveDriver == null || trail == null) return;
            if (liveDriver.IsInMenu || liveDriver.IsGameplayPaused) return;
            if (liveDriver.Session == null || !liveDriver.Session.BallInFlight) return;
            Transform flight = presenter != null ? presenter.FlightBallTransform : null;
            if (flight == null) return;
            if (!flight.gameObject.activeInHierarchy) return;
            if (lastAttached != flight)
                ApplyAttachToFlightBall(flight);
        }
    }
}
