using System;
using System.Collections.Generic;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Presents the Last Shot rules and five-on-five choreography in TrainingGym.
    /// </summary>
    public sealed class LastShotLiveController : MonoBehaviour, ILastShotLiveController
    {
        private readonly Dictionary<string, Transform> actorTransforms = new();
        private readonly Dictionary<string, LastShotDefenderMotion> defenderMotions = new();
        private readonly Dictionary<string, LastShotContestReaction> contestReactions = new();
        private ShotRandom contestRandom;
        private readonly Dictionary<Transform, ActorMotion> actorMotions = new();
        private TrainingGymShooterAnimator gymShooter;
        private TrainingGymCameraRig cameraRig;
        private bool gymShooterWasActive;
        private GameObject heldBall;
        private Material basketballMaterial;

        private sealed class ActorMotion
        {
            public AvatarShotMotionController Pose;
            public AvatarBodyProfile Profile;
            public DefenderArmRig ContestArms;
            public Action<float> RunCycle;
            public float Distance;
            public bool IsRunning;
            public AvatarShotPhase LastPhase;
            public float LastProgress;
        }

        // Restore the underlying run or idle pose before applying this mode's arm overlay again.
        private sealed class DefenderArmRig
        {
            private readonly Transform[] bones;
            private readonly Quaternion[] before = new Quaternion[6];
            private bool applied;

            public DefenderArmRig(Transform model)
            {
                var hierarchy = model.GetComponentsInChildren<Transform>(true);
                string[] names = { "RightArm", "RightForeArm", "RightHand", "LeftArm", "LeftForeArm", "LeftHand" };
                bones = Array.ConvertAll(names, suffix =>
                    Array.Find(hierarchy, bone => bone.name.EndsWith(suffix, StringComparison.Ordinal)));
            }

            public void Restore()
            {
                if (!applied) return;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null) bones[i].localRotation = before[i];
                applied = false;
            }

            public void Apply(Transform actor, float weight)
            {
                if (weight <= 0) return;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null) before[i] = bones[i].localRotation;
                applied = true;
                Aim(0, actor.TransformDirection(new Vector3(.27f, .96f, .30f)), weight);
                Aim(1, actor.TransformDirection(new Vector3(.12f, .98f, .25f)), weight);
                Aim(3, actor.TransformDirection(new Vector3(-.32f, .91f, .39f)), weight);
                Aim(4, actor.TransformDirection(new Vector3(-.16f, .96f, .27f)), weight);
            }

            private void Aim(int index, Vector3 direction, float weight)
            {
                var bone = bones[index];
                var child = bones[index + 1];
                if (bone == null || child == null || (child.position - bone.position).sqrMagnitude < 1e-6f) return;
                var rotation = Quaternion.FromToRotation(child.position - bone.position, direction);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * bone.rotation;
            }
        }

        public Func<Transform, Action<float>> BindRunCycle { private get; set; }
        public bool IsReplaying => replayActive;
        public LastShotContestResult ContestResult => tmacCampaign?.ContestResult ??
            activeSession?.ContestResult ?? LastShotContestResult.None;
        private readonly Dictionary<string, CourtPoint> sampledPoses = new();
        private readonly LastShotPositionTrail playerPositionTrail = new();
        private GameObject actorsRoot;
        private Transform userActor;
        private double calibratedShoulderX = double.NaN;
        private double playerCourtX;
        private double raisedSince = -1.0;
        private bool callArmed;
        private bool passWasIntercepted;
        private bool offBallTrackingAvailable;
        private GameObject flightBall;
        private Vector3 passBallStart;
        private Vector3 passBallEnd;
        private float passBallElapsed;
        private int challengeIndex;
        private LastShotSession activeSession;
        private LastShotTmacCampaign tmacCampaign;
        private readonly LastShotDailyProgressStore dailyProgress = new();
        private bool isActive;
        private bool isPaused;
        private bool officialAttempt;
        private bool replayActive;
        private double replayElapsedSeconds;
        private double lastDefenderActorTime = double.NaN;
        private double onBallReactionStartTime = double.NaN;
        private double chargeStartedAt = double.NaN;

        public bool IsActive => isActive;
        public int ChallengeIndex => challengeIndex;
        public LastShotSession Session => activeSession;
        public LastShotTmacCampaign TmacCampaign => tmacCampaign;
        public bool IsPaused => isPaused;
        public bool IsCharging => tmacCampaign != null ? tmacCampaign.IsCharging : activeSession != null && activeSession.IsCharging;
        public bool IsFinished => Phase == LastShotPhase.GameWinner || Phase == LastShotPhase.MissedShot ||
            Phase == LastShotPhase.BuzzerExpired || Phase == LastShotPhase.Overtime;
        public bool IsWinner => Phase == LastShotPhase.GameWinner;
        public bool PassWasIntercepted => passWasIntercepted || (activeSession != null && activeSession.PassWasIntercepted);
        public bool IsWaitingForPass => activeSession != null && activeSession.IsOffBallChallenge && Phase == LastShotPhase.LivePlay;
        public bool HasShotReplay => IsFinished && GetShotFlight() != null;
        public double PlayerCourtX => playerCourtX;
        public int HomeScore => tmacCampaign != null ? tmacCampaign.HomeScore : activeSession != null ? activeSession.HomeScore : 0;
        public int AwayScore => tmacCampaign != null ? tmacCampaign.AwayScore : activeSession != null ? activeSession.AwayScore : 0;
        public double RemainingClockSeconds => tmacCampaign != null ? tmacCampaign.ClockSeconds : activeSession != null ? activeSession.RemainingClockSeconds : 0.0;
        public double Power => tmacCampaign != null ? tmacCampaign.Power : activeSession != null ? activeSession.Power : 0.0;
        public LastShotPhase Phase => tmacCampaign != null ? ToLastShotPhase(tmacCampaign.Phase) : activeSession != null ? activeSession.Phase : LastShotPhase.Idle;
        public string ActiveChallengeTitle => LastShotSession.AllChallenges[challengeIndex].Title;
        public bool IsOfficialAttempt => officialAttempt;
        public string DailyAttemptStatusLabel => officialAttempt ? "今日正式挑战" : "练习模式 · 不计成绩";
        public string HomeTeamLabel => LastShotSession.AllChallenges[challengeIndex].ChallengeId == "ls-tmac-35s" ? "休斯顿火箭" : "你的球队";
        public string AwayTeamLabel => LastShotSession.AllChallenges[challengeIndex].ChallengeId switch
        {
            "ls-finals-98" => "卫冕冠军",
            "ls-game7" => "宿敌",
            "ls-corner-buried" => "主场球队",
            "ls-tmac-35s" => "圣安东尼奥马刺",
            _ => "宿敌"
        };

        public void SelectNextChallenge()
        {
            if (officialAttempt)
            {
                dailyProgress.SettleAbandonedAttempt();
                officialAttempt = false;
            }
            challengeIndex = (challengeIndex + 1) % LastShotSession.AllChallenges.Length;
            if (isActive) BeginChallenge(challengeIndex, false);
        }

        public void BeginChallenge(int index = -1)
        {
            BeginChallenge(index, false);
        }

        public bool BeginDailyChallenge()
        {
            var now = DateTime.UtcNow;
            bool startedOfficial = dailyProgress.TryBeginOfficialAttempt(now, out _);
            int dailyIndex = (int)LastShotRules.DailyScenarioForUtcDate(LastShotDailyProgressStore.DateKey(now));
            BeginChallenge(dailyIndex, startedOfficial);
            return startedOfficial;
        }

        public void BeginPractice(int index = -1)
        {
            BeginChallenge(index >= 0 ? index : challengeIndex, false);
        }

        private void BeginChallenge(int index, bool official)
        {
            if (index >= 0) challengeIndex = ((index % LastShotSession.AllChallenges.Length) + LastShotSession.AllChallenges.Length) % LastShotSession.AllChallenges.Length;
            ClearActors();

            var cfg = LastShotSession.AllChallenges[challengeIndex];
            uint seed = unchecked((uint)DateTime.UtcNow.Ticks);
            activeSession = new LastShotSession(cfg, foulSeed: seed);
            contestRandom = new ShotRandom(seed ^ 0xA125E704u);
            activeSession.Start();
            tmacCampaign = cfg.ChallengeId == LastShotSession.TMac35s.ChallengeId
                ? new LastShotTmacCampaign() : null;
            tmacCampaign?.Start();
            isPaused = false;
            officialAttempt = official;
            isActive = true;
            calibratedShoulderX = double.NaN;
            playerCourtX = 0.0;
            raisedSince = -1.0;
            callArmed = false;
            passWasIntercepted = false;
            offBallTrackingAvailable = false;
            replayActive = false;
            replayElapsedSeconds = 0.0;
            lastDefenderActorTime = double.NaN;
            defenderMotions.Clear();
            playerPositionTrail.Clear();
            onBallReactionStartTime = double.NaN;
            chargeStartedAt = double.NaN;

            SpawnActors(cfg);
            SyncActors();
            SyncHeldBall();
        }

        public void StopAndClear()
        {
            if (officialAttempt && !IsFinished) dailyProgress.SettleAbandonedAttempt();
            officialAttempt = false;
            isActive = false;
            isPaused = false;
            activeSession = null;
            tmacCampaign = null;
            replayActive = false;
            ClearActors();
        }

        public void SetPaused(bool value) => isPaused = value;

        public bool ReplayLastShot()
        {
            var shotFlight = GetShotFlight();
            if (!IsFinished || shotFlight == null) return false;
            replayActive = true;
            replayElapsedSeconds = 0.0;
            ClearFlightBall();
            flightBall = CreateBall("LastShot_Replay_Ball");
            if (cameraRig != null) cameraRig.SetBallAnchor(flightBall.transform);
            SyncReplayBall(shotFlight);
            return true;
        }

        public void StopReplay()
        {
            if (!replayActive) return;
            replayActive = false;
            ClearFlightBall();
            if (cameraRig != null) cameraRig.SetBallAnchor(null);
        }

        public void OnChargePressed()
        {
            if (!isActive || isPaused || activeSession == null) return;
            if (activeSession.IsOffBallChallenge && userActor != null)
            {
                SyncActors();
                activeSession.SetOffBallShotOrigin(new CourtPoint { x = userActor.position.x, y = 2.52, z = userActor.position.z });
            }
            bool began = tmacCampaign != null ? tmacCampaign.BeginCharge() : activeSession.BeginCharge();
            if (began)
            {
                contestReactions.Clear();
                chargeStartedAt = ActorTime;
                IosHapticsBridge.Trigger(HapticCueKind.SweetSpotTick);
            }
        }

        public void OnChargeReleased()
        {
            if (!isActive || isPaused || activeSession == null) return;
            double strength = Phase == LastShotPhase.CatchAndShoot ? ContestStrengthAtRelease() : 0;
            double roll = strength >= .38 ? contestRandom.Roll() : 1;
            bool released = tmacCampaign != null
                ? tmacCampaign.ReleaseShot(strength, roll)
                : activeSession.ReleaseShot(NearestDefenderDistanceToShotOrigin(), strength, roll);
            chargeStartedAt = double.NaN;
            if (released)
            {
                SpawnFlightBall();
                IosHapticsBridge.Trigger(HapticCueKind.ReleaseSnap);
            }
        }

        public void OnChargeCancelled()
        {
            if (tmacCampaign != null) tmacCampaign.CancelCharge();
            else activeSession?.CancelCharge();
            contestReactions.Clear();
            chargeStartedAt = double.NaN;
        }

        public void ApplyOffBallSample(LastShotOffBallSample sample, double sampleTime)
        {
            if (!isActive || isPaused || activeSession == null || !activeSession.IsOffBallChallenge || !sample.IsValid)
            {
                if (activeSession != null && activeSession.IsOffBallChallenge) offBallTrackingAvailable = false;
                raisedSince = -1.0;
                return;
            }

            offBallTrackingAvailable = true;

            if (double.IsNaN(calibratedShoulderX))
                calibratedShoulderX = sample.ShoulderCenterX;

            // Match the Web off-ball lane: only horizontal shoulder movement moves the player.
            // The camera remains stationary, so a user never has to chase a moving HUD zone.
            double offset = sample.ShoulderCenterX - calibratedShoulderX;
            double deadOffset = Math.Abs(offset) < 0.012 ? 0.0 : offset;
            playerCourtX = Math.Max(-4.45, Math.Min(4.45, deadOffset * 23.0));


            if (!sample.CanReadHands)
            {
                raisedSince = -1.0;
                return;
            }

            if (!sample.HandsRaised)
            {
                callArmed = true;
                raisedSince = -1.0;
                return;
            }

            if (!callArmed || Phase != LastShotPhase.LivePlay) return;
            if (raisedSince < 0.0) raisedSince = sampleTime;
            if (sampleTime - raisedSince < 0.065) return;

            callArmed = false;
            raisedSince = -1.0;
            SyncActors();
            bool intercepted = IsPassLaneIntercepted();
            if (activeSession.ReceiveOffBallPass(intercepted))
            {
                passWasIntercepted = intercepted;
                if (!intercepted) SpawnPassBall();
            }
        }

        private bool IsPassLaneIntercepted()
        {
            if (!actorTransforms.TryGetValue("ally0", out var passer) || passer == null || userActor == null)
                return true;
            Vector3 start = passer.position + Vector3.up * 1.2f;
            Vector3 end = userActor.position + Vector3.up * 1.15f;
            Vector3 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            foreach (var kv in actorTransforms)
            {
                if (!kv.Key.StartsWith("foe", StringComparison.Ordinal) || kv.Value == null) continue;
                Vector3 defender = kv.Value.position + Vector3.up * 1.15f;
                float t = lengthSquared < 1e-5f ? 0f : Mathf.Clamp01(Vector3.Dot(defender - start, segment) / lengthSquared);
                Vector3 closest = start + segment * t;
                if (Vector3.Distance(defender, closest) < 0.72f) return true;
            }
            return false;
        }

        private double NearestDefenderDistanceToShotOrigin()
        {
            if (activeSession == null || activeSession.IsOffBallChallenge) return double.PositiveInfinity;
            var origin = activeSession.Config.ShotOrigin;
            double nearest = double.PositiveInfinity;
            foreach (var kv in actorTransforms)
            {
                if (!kv.Key.StartsWith("foe", StringComparison.Ordinal) || kv.Value == null) continue;
                double dx = kv.Value.position.x - origin.x;
                double dz = kv.Value.position.z - origin.z;
                nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dz * dz));
            }
            return nearest;
        }

        private void Update()
        {
            if (!isActive || isPaused || activeSession == null) return;
            if (activeSession.IsOffBallChallenge && !offBallTrackingAvailable && !replayActive &&
                (Phase == LastShotPhase.LivePlay || Phase == LastShotPhase.CatchAndShoot)) return;
            var prevPhase = Phase;
            if (tmacCampaign != null) tmacCampaign.Advance(Time.deltaTime);
            else activeSession.Advance(Time.deltaTime);
            SyncActors();
            if (replayActive) replayElapsedSeconds += Time.unscaledDeltaTime;
            SyncFlightBall();
            SyncHeldBall();
            if (replayActive && replayElapsedSeconds >= GetShotFlight().Duration)
            {
                replayActive = false;
                ClearFlightBall();
            }

            if (prevPhase != Phase)
            {
                if (IsFinished && officialAttempt)
                {
                    dailyProgress.RecordOfficialResult(DateTime.UtcNow, IsWinner);
                    officialAttempt = false;
                }
                if (Phase == LastShotPhase.GameWinner)
                {
                    IosHapticsBridge.Trigger(HapticCueKind.HeroCelebration);
                    BroadcastMessage("TriggerCheerWave", 1.0f, SendMessageOptions.DontRequireReceiver);
                }
                else if (Phase == LastShotPhase.MissedShot || Phase == LastShotPhase.BuzzerExpired || Phase == LastShotPhase.Overtime)
                {
                    IosHapticsBridge.Trigger(HapticCueKind.BuzzerRumble);
                }
            }
        }

        private void SpawnActors(LastShotChallengeConfig cfg)
        {
            actorsRoot = new GameObject("LastShot_5v5_Actors");

            gymShooter = FindFirstObjectByType<TrainingGymShooterAnimator>();
            cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            var fallback = gymShooter != null ? gymShooter.gameObject : null;
            foreach (var track in cfg.Actors)
            {
                string avatar = track.IsAlly ? "star30" : "nvidia23";
                var actor = SpawnActor(track.Id, avatar, fallback, (float)track.HeightScale);
                actorTransforms.Add(track.Id, actor);
            }
            string player = tmacCampaign != null ? "jean" : null;
            userActor = SpawnActor("player", player, fallback, 1f);
            if (cameraRig != null) cameraRig.SetLastShotAnchor(userActor);
            if (gymShooter != null && actorMotions.ContainsKey(userActor))
            {
                gymShooterWasActive = gymShooter.gameObject.activeSelf;
                gymShooter.gameObject.SetActive(false);
            }
            else gymShooter = null;

            heldBall = CreateBall("LastShot_Held_Ball");
            heldBall.SetActive(false);
        }

        private Transform SpawnActor(string id, string avatarId, GameObject fallback, float scale)
        {
            var anchor = new GameObject("LastShot_" + id).transform;
            anchor.SetParent(actorsRoot.transform, false);
            var source = avatarId == null ? fallback : Resources.Load<GameObject>("AiBA/Avatars/" + avatarId);
            if (source == null) source = fallback;
            if (source == null)
            {
                Debug.LogWarning("[AiBA][MODE-06] No rigged avatar available for " + id);
                return anchor;
            }

            var model = Instantiate(source, anchor, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale *= scale;
            foreach (var behaviour in model.GetComponentsInChildren<TrainingGymShooterAnimator>(true))
                behaviour.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;

            var profile = model.GetComponent<AvatarBodyProfile>();
            if (profile != null && profile.heldBall != null) profile.heldBall.gameObject.SetActive(false);
            var pose = model.GetComponent<AvatarShotMotionController>();
            if (pose == null)
            {
                DisposeVisual(model);
                return anchor;
            }
            var runCycle = BindRunCycle?.Invoke(model.transform);
            pose.EvaluatePhase(AvatarShotPhase.Catch, 0f, Vector3.zero, Quaternion.identity, false);
            actorMotions.Add(anchor, new ActorMotion
            {
                Pose = pose, Profile = profile, RunCycle = runCycle,
                ContestArms = id.StartsWith("foe", StringComparison.Ordinal) ? new DefenderArmRig(model.transform) : null
            });
            return anchor;
        }

        private bool IsFreeThrowSetup => tmacCampaign != null
            ? tmacCampaign.Phase == TmacCampaignPhase.FreeThrowIntro ||
              tmacCampaign.IsFreeThrowReady || tmacCampaign.IsFreeThrowInFlight
            : Phase == LastShotPhase.FreeThrowPause || Phase == LastShotPhase.FreeThrowReady ||
              activeSession.IsFreeThrowFlight;

        private double ActorTime => tmacCampaign?.StageElapsedSeconds ?? activeSession.ElapsedSeconds;

        private double ContestStrengthAtRelease()
        {
            if (userActor == null) return 0;
            double strength = 0;
            foreach (var pair in actorTransforms)
            {
                if (!pair.Key.StartsWith("foe", StringComparison.Ordinal)) continue;
                double rise = contestReactions.TryGetValue(pair.Key, out var reaction) ? reaction.Rise(ActorTime) : 0;
                strength = Math.Max(strength, LastShotContest.Strength(
                    Vector3.Distance(Ground(pair.Value.position), Ground(userActor.position)), rise));
            }
            return strength;
        }

        private void ScheduleContest(double actorTime, Vector3 playerPosition)
        {
            if (Phase != LastShotPhase.CatchAndShoot || !IsCharging || double.IsNaN(chargeStartedAt) ||
                contestReactions.Count > 0 || actorTime < chargeStartedAt + LastShotContestReaction.ChargeCueSeconds)
                return;

            double cue = chargeStartedAt + LastShotContestReaction.ChargeCueSeconds;
            foreach (var pair in sampledPoses)
            {
                if (!pair.Key.StartsWith("foe", StringComparison.Ordinal)) continue;
                double distance = Vector3.Distance(GroundPosition(pair.Value), playerPosition);
                contestReactions.Add(pair.Key, new LastShotContestReaction(cue, distance,
                    contestRandom.Roll(), contestRandom.Roll()));
            }
        }

        private void SyncActors()
        {
            if (activeSession == null || userActor == null) return;
            double actorTime = ActorTime;
            activeSession.SampleAllActorsAt(actorTime, sampledPoses);
            Vector3 hoop = new Vector3(TrainingGymConfig.HoopCenter.x, 0f, TrainingGymConfig.HoopCenter.z);
            bool onFreeThrowLine = IsFreeThrowSetup;
            if (onFreeThrowLine) PositionFreeThrowLineup(hoop);

            double defenderDelta = 0.0;
            if (!double.IsNaN(lastDefenderActorTime) && actorTime + 1e-6 < lastDefenderActorTime)
            {
                defenderMotions.Clear(); // T-Mac stage clock reset: start defenders from their authored formation.
                contestReactions.Clear();
                playerPositionTrail.Clear();
                onBallReactionStartTime = double.NaN;
            }
            else if (!double.IsNaN(lastDefenderActorTime))
                defenderDelta = Math.Max(0.0, actorTime - lastDefenderActorTime);
            lastDefenderActorTime = actorTime;

            CourtPoint origin = onFreeThrowLine ? LastShotSession.FreeThrowOrigin
                : tmacCampaign != null ? tmacCampaign.SamplePlayerPosition() : activeSession.CurrentShotOrigin;
            var playerPosition = GroundPosition(origin);
            if (replayActive)
                playerPosition = GroundPosition(GetShotFlight().SampleAt(0).Position);
            if (activeSession.IsOffBallChallenge && (Phase == LastShotPhase.LivePlay || Phase == LastShotPhase.PassInFlight ||
                (Phase == LastShotPhase.CatchAndShoot && !IsCharging)))
                playerPosition = new Vector3((float)playerCourtX, 0f, -3.05f - (float)Math.Abs(playerCourtX) * 0.12f);

            var playerCourtPosition = new CourtPoint { x = playerPosition.x, y = 0, z = playerPosition.z };
            playerPositionTrail.Record(actorTime, playerCourtPosition);
            if (!onFreeThrowLine)
            {
                var tracksById = new Dictionary<string, LastShotActorTrack>();
                foreach (var track in activeSession.Config.Actors) tracksById[track.Id] = track;
                foreach (var track in activeSession.Config.Actors)
                {
                    if (track.IsAlly || track.Id == "foe0" || track.IsHelpDefender ||
                        string.IsNullOrEmpty(track.MarksActorId) ||
                        !tracksById.TryGetValue(track.MarksActorId, out var markedTrack) ||
                        !sampledPoses.TryGetValue(track.Id, out _)) continue;
                    var motion = GetDefenderMotion(track.Id);
                    sampledPoses[track.Id] = LastShotDefensiveTracking.Update(track, markedTrack,
                        actorTime, defenderDelta,
                        new CourtPoint { x = hoop.x, z = hoop.z }, motion);
                }
                ApplyOnBallDefense(actorTime, defenderDelta, hoop, playerCourtPosition);
            }

            if (!onFreeThrowLine)
            {
                LastShotActorSpacing.Separate(activeSession.Config.Actors, sampledPoses,
                    new CourtPoint { x = playerPosition.x, z = playerPosition.z });
                foreach (var pair in defenderMotions)
                    if (sampledPoses.TryGetValue(pair.Key, out var position))
                        LastShotDefensiveTracking.Rebase(pair.Value, position);
            }

            ScheduleContest(actorTime, playerPosition);
            foreach (var pair in sampledPoses)
            {
                if (!actorTransforms.TryGetValue(pair.Key, out var actor)) continue;
                var position = GroundPosition(pair.Value);
                actorMotions.TryGetValue(actor, out var motion);
                motion?.ContestArms?.Restore();
                var reaction = default(LastShotContestReaction);
                bool hasReaction = !onFreeThrowLine && !replayActive && contestReactions.TryGetValue(pair.Key, out reaction);
                float hands = hasReaction ? (float)reaction.ArmLift(actorTime) : 0f;
                PoseActor(actor, position, hoop, false, onFreeThrowLine, hands > 0 ? playerPosition : null);
                if (hasReaction)
                {
                    actor.position += Vector3.up * (float)reaction.JumpHeight(actorTime);
                    motion?.ContestArms?.Apply(actor, hands);
                }
            }
            PoseActor(userActor, playerPosition, hoop, true, onFreeThrowLine);
        }

        private LastShotDefenderMotion GetDefenderMotion(string actorId)
        {
            if (defenderMotions.TryGetValue(actorId, out var motion)) return motion;
            motion = new LastShotDefenderMotion();
            defenderMotions.Add(actorId, motion);
            return motion;
        }

        private void ApplyOnBallDefense(double actorTime, double deltaTime, Vector3 hoop, CourtPoint playerPosition)
        {
            if (!actorTransforms.ContainsKey("foe0") || !sampledPoses.TryGetValue("foe0", out var sampled)) return;

            LastShotActorTrack track = null;
            foreach (var candidate in activeSession.Config.Actors)
                if (candidate.Id == "foe0") { track = candidate; break; }
            if (track == null || !sampledPoses.TryGetValue(track.Id, out sampled)) return;

            bool offBall = activeSession.IsOffBallChallenge;
            bool inPossession = Phase == LastShotPhase.CatchAndShoot;
            bool passing = Phase == LastShotPhase.PassInFlight;
            if (!offBall && !inPossession && !passing && !defenderMotions.ContainsKey(track.Id)) return;

            if (offBall && Phase == LastShotPhase.LivePlay)
            {
                var motion = GetDefenderMotion(track.Id);
                var seen = playerPositionTrail.SampleAt(actorTime - 0.25, playerPosition);
                sampledPoses[track.Id] = LastShotDefensiveTracking.UpdateTowardMark(track, sampled,
                    seen, deltaTime, new CourtPoint { x = hoop.x, z = hoop.z }, motion,
                    gapMeters: 1.22, maxSpeed: 2.70, acceleration: 6.60);
                return;
            }

            if (offBall && passing && double.IsNaN(onBallReactionStartTime))
                onBallReactionStartTime = actorTime;
            if (offBall && inPossession && double.IsNaN(onBallReactionStartTime))
                onBallReactionStartTime = actorTime - activeSession.PassFlightRemainingSeconds - 0.30;
            if (!offBall && inPossession && double.IsNaN(onBallReactionStartTime))
            {
                onBallReactionStartTime = tmacCampaign != null
                    ? tmacCampaign.CurrentStage.CutSeconds
                    : activeSession.Config.PassAtSeconds;
                sampled = track.SamplePosition(onBallReactionStartTime);
            }

            if ((offBall && (passing || inPossession)) || (!offBall && inPossession))
            {
                var motion = GetDefenderMotion(track.Id);
                double reactionDelay = offBall ? 0.30 : LastShotDefensiveTracking.ReactionDelaySeconds;
                if (!LastShotDefensiveTracking.ReactionComplete(actorTime, onBallReactionStartTime, reactionDelay))
                {
                    sampledPoses[track.Id] = motion.Initialized
                        ? LastShotDefensiveTracking.DecelerateToHold(motion, deltaTime,
                            LastShotDefensiveTracking.AccelerationMetersPerSecondSquared)
                        : LastShotDefensiveTracking.Hold(track, sampled, motion);
                    return;
                }

                bool charging = inPossession && IsCharging && !double.IsNaN(chargeStartedAt);
                double chargeSeconds = charging ? Math.Max(0.0, actorTime - chargeStartedAt) : 0.0;
                double pressure = Math.Max(0.0, Math.Min(1.0, (chargeSeconds - 0.9) / 1.1));
                double gap = charging ? 1.25 - 0.24 * pressure : (inPossession ? 1.25 : 1.6);
                var currentPosition = sampledPoses[track.Id];
                double dx = currentPosition.x - playerPosition.x;
                double dz = currentPosition.z - playerPosition.z;
                bool closing = Math.Sqrt(dx * dx + dz * dz) > gap + 0.25;
                double maxSpeed = offBall ? (closing ? 3.35 : 3.10) :
                    (closing ? 4.60 : LastShotDefensiveTracking.MaximumMarkSpeedMetersPerSecond);
                double acceleration = closing ? LastShotDefensiveTracking.AccelerationMetersPerSecondSquared * 1.35
                    : LastShotDefensiveTracking.AccelerationMetersPerSecondSquared;
                sampledPoses[track.Id] = LastShotDefensiveTracking.UpdateTowardMark(track, sampled,
                    playerPosition, deltaTime, new CourtPoint { x = hoop.x, z = hoop.z }, motion,
                    gap, maxSpeed, acceleration);
                return;
            }

            if (defenderMotions.TryGetValue(track.Id, out var existingMotion))
            {
                if (Phase == LastShotPhase.BallInFlight || Phase == LastShotPhase.Interlude)
                    sampledPoses[track.Id] = LastShotDefensiveTracking.UpdateTowardPoint(track, sampled,
                        track.SamplePosition(actorTime), deltaTime, existingMotion, maxSpeed: 2.6, acceleration: 10.0);
                else if (Phase == LastShotPhase.FoulCall || IsFinished)
                    sampledPoses[track.Id] = LastShotDefensiveTracking.Hold(track, sampled, existingMotion);
            }
        }

        private static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0, p.z);
        private static Vector3 GroundPosition(CourtPoint p) => new Vector3((float)p.x, 0, (float)p.z);

        private void PositionFreeThrowLineup(Vector3 hoop)
        {
            float baseline = hoop.z - 1.2f;
            sampledPoses["foe0"] = new CourtPoint { x = -2.45, z = baseline + 2.1 };
            sampledPoses["foe1"] = new CourtPoint { x = 2.45, z = baseline + 2.1 };
            sampledPoses["ally0"] = new CourtPoint { x = -2.45, z = baseline + 3.0 };
            sampledPoses["ally1"] = new CourtPoint { x = 2.45, z = baseline + 3.0 };
            sampledPoses["foe2"] = new CourtPoint { x = -2.45, z = baseline + 3.9 };
            SetFreeThrowArcPosition("foe3", -48, 7.2f, hoop);
            SetFreeThrowArcPosition("foe4", 48, 7.2f, hoop);
            SetFreeThrowArcPosition("ally2", -78, 7f, hoop);
            SetFreeThrowArcPosition("ally3", 78, 7f, hoop);
        }

        private void SetFreeThrowArcPosition(string id, float angle, float radius, Vector3 hoop)
        {
            float radians = angle * Mathf.Deg2Rad;
            sampledPoses[id] = new CourtPoint { x = hoop.x + Mathf.Sin(radians) * radius, z = hoop.z + Mathf.Cos(radians) * radius };
        }

        private void PoseActor(Transform actor, Vector3 position, Vector3 hoop, bool player, bool stationary,
            Vector3? contestTarget = null)
        {
            bool rigged = actorMotions.TryGetValue(actor, out var motion);
            Vector3 delta = position - Ground(actor.position);
            bool onStoryCut = player && tmacCampaign?.IsCutting == true;
            bool moving = delta.sqrMagnitude > 0.000001f && delta.sqrMagnitude < 0.25f;
            bool running = rigged && !stationary && moving && (!player || IsWaitingForPass || onStoryCut);
            Vector3 heading = running ? delta
                : onStoryCut ? GroundPosition(tmacCampaign.ShotOrigin) - position : hoop - position;
            if (!player && actor.name.EndsWith("_foe0", StringComparison.Ordinal) && userActor != null &&
                (Phase == LastShotPhase.CatchAndShoot ||
                 activeSession != null && activeSession.IsOffBallChallenge && Phase == LastShotPhase.LivePlay))
                heading = userActor.position - position;
            if (contestTarget.HasValue) heading = contestTarget.Value - position;
            Quaternion facing = heading.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(heading, Vector3.up) : actor.rotation;
            actor.SetPositionAndRotation(position, facing);
            if (!rigged) return;
            if (running && motion.RunCycle != null)
            {
                motion.Distance += delta.magnitude;
                motion.RunCycle(motion.Distance);
                motion.IsRunning = true;
                return;
            }
            if (!player && !motion.IsRunning) return;
            bool wasRunning = motion.IsRunning;
            motion.IsRunning = false;
            AvatarShotPhase phase = AvatarShotPhase.Catch;
            float progress = 0f;
            if (player && IsCharging)
            {
                phase = AvatarShotPhase.Charge;
                progress = (float)(Power / 100.0);
            }
            else if (player && (Phase == LastShotPhase.BallInFlight || replayActive))
            {
                float age = (float)(replayActive ? replayElapsedSeconds :
                    tmacCampaign != null ? tmacCampaign.ShotFlightElapsedSeconds : activeSession.ShotFlightElapsedSeconds);
                if (age < 0.14f) { phase = AvatarShotPhase.Release; progress = age / 0.14f; }
                else if (age < 0.42f) { phase = AvatarShotPhase.FollowThrough; progress = (age - 0.14f) / 0.28f; }
                else if (age < 0.82f) { phase = AvatarShotPhase.Land; progress = (age - 0.42f) / 0.4f; }
            }
            if (!wasRunning && phase == motion.LastPhase && Mathf.Approximately(progress, motion.LastProgress)) return;
            motion.LastPhase = phase;
            motion.LastProgress = progress;
            motion.Pose.EvaluatePhase(phase, progress, position, facing, false);
        }

        private void SyncHeldBall()
        {
            if (heldBall == null) return;
            if (tmacCampaign?.IsSelfDribbling == true)
            {
                float bounce = Mathf.Abs(Mathf.Sin((float)ActorTime * 10.5f));
                heldBall.SetActive(true);
                heldBall.transform.position = userActor.position + userActor.forward * .42f + userActor.right * .24f
                    + Vector3.up * (.16f + .52f * bounce);
                return;
            }

            Transform holder = null;
            if (Phase == LastShotPhase.CatchAndShoot || Phase == LastShotPhase.FreeThrowReady) holder = userActor;
            if (Phase == LastShotPhase.LivePlay) actorTransforms.TryGetValue("ally0", out holder);
            heldBall.SetActive(holder != null);
            if (holder != null)
            {
                var position = BallHandPosition(holder);
                if (!activeSession.IsOffBallChallenge && Phase == LastShotPhase.LivePlay)
                {
                    double passAt = tmacCampaign != null ? tmacCampaign.CurrentStage.CutSeconds : activeSession.Config.PassAtSeconds;
                    double elapsed = tmacCampaign != null ? tmacCampaign.StageElapsedSeconds : activeSession.ElapsedSeconds;
                    float progress = Mathf.Clamp01((float)(1.0 - (passAt - elapsed) / 0.48));
                    position = PassPosition(position, BallHandPosition(userActor), progress);
                }
                heldBall.transform.position = position;
            }
        }

        private Vector3 BallHandPosition(Transform holder)
        {
            if (actorMotions.TryGetValue(holder, out var motion) && motion.Profile != null &&
                motion.Profile.rightHandBone != null)
            {
                var profile = motion.Profile;
                Transform rh = profile.rightHandBone;
                Transform lh = profile.leftHandBone;
                float ballR = TrainingGymConfig.BallRadius;
                float offset = profile.handBallNormalOffsetMeters;
                if (motion.LastPhase == AvatarShotPhase.Release)
                {
                    Vector3 push = (Vector3.up * 0.72f + holder.forward * 0.69f).normalized;
                    return rh.position + push * (ballR + offset);
                }
                Vector3 cradle = lh != null
                    ? (motion.LastPhase == AvatarShotPhase.Charge
                        ? Vector3.Lerp(rh.position, lh.position, 0.38f)
                        : (rh.position + lh.position) * 0.5f)
                    : rh.position;
                Vector3 dir = motion.LastPhase == AvatarShotPhase.Charge
                    ? (Vector3.up * 0.58f + holder.forward * 0.81f).normalized
                    : (holder.forward * 0.78f + Vector3.up * 0.62f).normalized;
                return cradle + dir * (ballR * 0.62f + offset);
            }
            return holder.position + Vector3.up * 1.45f + holder.forward * 0.35f;
        }

        private void ClearActors()
        {
            if (cameraRig != null) cameraRig.SetLastShotAnchor(null);
            if (gymShooter != null && gymShooterWasActive) gymShooter.gameObject.SetActive(true);
            gymShooter = null;
            actorTransforms.Clear();
            actorMotions.Clear();
            defenderMotions.Clear();
            contestReactions.Clear();
            heldBall = null;
            userActor = null;
            ClearFlightBall();
            if (actorsRoot != null)
            {
                if (Application.isPlaying) Destroy(actorsRoot);
                else DestroyImmediate(actorsRoot);
                actorsRoot = null;
            }
        }

        private void SpawnFlightBall()
        {
            ClearFlightBall();
            if (tmacCampaign?.ShotFlight == null && activeSession?.ShotFlight == null) return;
            flightBall = CreateBall("LastShot_Live_Ball");
            if (cameraRig != null) cameraRig.SetBallAnchor(flightBall.transform);
        }

        private void SpawnPassBall()
        {
            if (!actorTransforms.TryGetValue("ally0", out var passer) || passer == null || userActor == null) return;
            ClearFlightBall();
            flightBall = CreateBall("LastShot_Pass_Ball");
            if (cameraRig != null) cameraRig.SetBallAnchor(flightBall.transform);
            passBallStart = BallHandPosition(passer);
            passBallEnd = BallHandPosition(userActor);
            passBallElapsed = 0f;
        }

        private GameObject CreateBall(string name)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = name;
            ball.transform.SetParent(actorsRoot.transform, false);
            ball.transform.localScale = Vector3.one * (TrainingGymConfig.BallRadius * 2f);
            var collider = ball.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            if (!BasketballFactory.Apply(ball))
                ball.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(0.92f, 0.29f, 0.045f));
            return ball;
        }

        private void SyncFlightBall()
        {
            if (flightBall == null || activeSession == null) return;
            if (replayActive)
            {
                SyncReplayBall(GetShotFlight());
                return;
            }
            if (Phase == LastShotPhase.PassInFlight)
            {
                passBallElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(passBallElapsed / 0.48f);
                flightBall.transform.position = PassPosition(passBallStart, passBallEnd, u);
                return;
            }
            var shotFlight = tmacCampaign?.ShotFlight ?? activeSession.ShotFlight;
            if (shotFlight == null || Phase != LastShotPhase.BallInFlight)
            {
                ClearFlightBall();
                return;
            }
            var sample = shotFlight.SampleAt(tmacCampaign != null
                ? tmacCampaign.ShotFlightElapsedSeconds
                : activeSession.ShotFlightElapsedSeconds);
            flightBall.transform.position = new Vector3((float)sample.Position.x, (float)sample.Position.y, (float)sample.Position.z);
            flightBall.transform.Rotate(Vector3.right, 500f * Time.deltaTime, Space.Self);
        }

        private BallFlight GetShotFlight() => tmacCampaign?.ShotFlight ?? activeSession?.ShotFlight;

        private static Vector3 PassPosition(Vector3 from, Vector3 to, float u) =>
            Vector3.Lerp(from, to, u) + Vector3.up * (0.5f * Mathf.Sin(Mathf.PI * u));

        private void SyncReplayBall(BallFlight shotFlight)
        {
            if (!replayActive || flightBall == null || shotFlight == null) return;
            var sample = shotFlight.SampleAt(Math.Min(replayElapsedSeconds, shotFlight.Duration));
            flightBall.transform.position = new Vector3((float)sample.Position.x, (float)sample.Position.y, (float)sample.Position.z);
            flightBall.transform.Rotate(Vector3.right, 500f * Time.deltaTime, Space.Self);
        }

        private void ClearFlightBall()
        {
            if (cameraRig != null)
                cameraRig.SetBallAnchor(heldBall != null && heldBall.activeInHierarchy ? heldBall.transform : null);
            if (flightBall == null) return;
            if (Application.isPlaying) Destroy(flightBall);
            else DestroyImmediate(flightBall);
            flightBall = null;
        }

        private static void DisposeVisual(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        private static Material MakeMat(Color c)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = c;
            return mat;
        }

        private static LastShotPhase ToLastShotPhase(TmacCampaignPhase phase) => phase switch
        {
            TmacCampaignPhase.LivePlay => LastShotPhase.LivePlay,
            TmacCampaignPhase.CatchAndShoot => LastShotPhase.CatchAndShoot,
            TmacCampaignPhase.BallInFlight => LastShotPhase.BallInFlight,
            TmacCampaignPhase.Interlude => LastShotPhase.Interlude,
            TmacCampaignPhase.FoulCall => LastShotPhase.FoulCall,
            TmacCampaignPhase.FreeThrowIntro => LastShotPhase.FoulCall,
            TmacCampaignPhase.FreeThrowReady => LastShotPhase.FreeThrowReady,
            TmacCampaignPhase.Won => LastShotPhase.GameWinner,
            TmacCampaignPhase.Missed => LastShotPhase.MissedShot,
            TmacCampaignPhase.TimedOut => LastShotPhase.BuzzerExpired,
            _ => LastShotPhase.Idle
        };

        private void OnDestroy()
        {
            ClearActors();
            DisposeVisual(basketballMaterial);
        }
    }
}
