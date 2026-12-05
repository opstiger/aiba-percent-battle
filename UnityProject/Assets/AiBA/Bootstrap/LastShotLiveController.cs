using System;
using System.Collections.Generic;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Live 3D controller for MODE-06 (Last Shot): spawns 9 grounded 3D teammates/defenders
    /// executing exact 5v5 piecewise-linear choreography from LastShotSession, handles hold-to-charge
    /// catch-and-shoot input & NBA buzzer-beater evaluation directly in TrainingGym.
    /// </summary>
    public sealed class LastShotLiveController : MonoBehaviour, ILastShotLiveController
    {
        private readonly Dictionary<string, Transform> actorTransforms = new();
        private readonly Dictionary<string, CourtPoint> sampledPoses = new();
        private GameObject actorsRoot;
        private int challengeIndex;
        private LastShotSession activeSession;
        private LastShotTmacCampaign tmacCampaign;
        private readonly LastShotDailyProgressStore dailyProgress = new();
        private bool isActive;
        private bool isPaused;
        private bool officialAttempt;

        public bool IsActive => isActive;
        public int ChallengeIndex => challengeIndex;
        public LastShotSession Session => activeSession;
        public LastShotTmacCampaign TmacCampaign => tmacCampaign;
        public bool IsPaused => isPaused;
        public bool IsCharging => tmacCampaign != null ? tmacCampaign.IsCharging : activeSession != null && activeSession.IsCharging;
        public bool IsFinished => Phase == LastShotPhase.GameWinner || Phase == LastShotPhase.MissedShot || Phase == LastShotPhase.BuzzerExpired;
        public bool IsWinner => Phase == LastShotPhase.GameWinner;
        public int HomeScore => tmacCampaign != null ? tmacCampaign.HomeScore : activeSession != null ? activeSession.HomeScore : 0;
        public int AwayScore => tmacCampaign != null ? tmacCampaign.AwayScore : activeSession != null ? activeSession.AwayScore : 0;
        public double RemainingClockSeconds => tmacCampaign != null ? tmacCampaign.ClockSeconds : activeSession != null ? activeSession.RemainingClockSeconds : 0.0;
        public double Power => tmacCampaign != null ? tmacCampaign.Power : activeSession != null ? activeSession.Power : 0.0;
        public LastShotPhase Phase => tmacCampaign != null ? ToLastShotPhase(tmacCampaign.Phase) : activeSession != null ? activeSession.Phase : LastShotPhase.Idle;
        public string ActiveChallengeTitle => LastShotSession.AllChallenges[challengeIndex].Title;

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
            activeSession = new LastShotSession(cfg);
            activeSession.Start();
            tmacCampaign = cfg.ChallengeId == LastShotSession.TMac35s.ChallengeId
                ? new LastShotTmacCampaign() : null;
            tmacCampaign?.Start();
            isPaused = false;
            officialAttempt = official;
            isActive = true;

            SpawnActors(cfg);
            SyncActors();
        }

        public void StopAndClear()
        {
            if (officialAttempt && !IsFinished) dailyProgress.SettleAbandonedAttempt();
            officialAttempt = false;
            isActive = false;
            isPaused = false;
            activeSession = null;
            tmacCampaign = null;
            ClearActors();
        }

        public void SetPaused(bool value) => isPaused = value;

        public void OnChargePressed()
        {
            if (!isActive || isPaused || activeSession == null) return;
            bool began = tmacCampaign != null ? tmacCampaign.BeginCharge() : activeSession.BeginCharge();
            if (began)
                IosHapticsBridge.Trigger(HapticCueKind.SweetSpotTick);
        }

        public void OnChargeReleased()
        {
            if (!isActive || isPaused || activeSession == null) return;
            bool released = tmacCampaign != null ? tmacCampaign.ReleaseShot() : activeSession.ReleaseShot();
            if (released)
                IosHapticsBridge.Trigger(HapticCueKind.ReleaseSnap);
        }

        public void OnChargeCancelled()
        {
            if (tmacCampaign != null) tmacCampaign.CancelCharge();
            else activeSession?.CancelCharge();
        }

        private void Update()
        {
            if (!isActive || isPaused || activeSession == null) return;
            var prevPhase = Phase;
            if (tmacCampaign != null) tmacCampaign.Advance(Time.deltaTime);
            else activeSession.Advance(Time.deltaTime);
            SyncActors();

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
                else if (Phase == LastShotPhase.MissedShot || Phase == LastShotPhase.BuzzerExpired)
                {
                    IosHapticsBridge.Trigger(HapticCueKind.BuzzerRumble);
                }
            }
        }

        private void SpawnActors(LastShotChallengeConfig cfg)
        {
            actorsRoot = new GameObject("LastShot_5v5_Actors");
            actorsRoot.transform.SetParent(transform, false);

            Material allyMat = MakeMat(new Color(0.92f, 0.94f, 0.96f));
            Material allyShorts = MakeMat(new Color(0.78f, 0.08f, 0.16f));
            Material foeMat = MakeMat(new Color(0.18f, 0.22f, 0.34f));
            Material foeShorts = MakeMat(new Color(0.10f, 0.13f, 0.20f));
            Material skinMat = MakeMat(new Color(0.76f, 0.56f, 0.42f));

            foreach (var track in cfg.Actors)
            {
                var actorGo = new GameObject($"LastShot_{track.Id}");
                actorGo.transform.SetParent(actorsRoot.transform, false);
                float h = (float)track.HeightScale;
                actorGo.transform.localScale = new Vector3(h, h, h);

                Material jersey = track.IsAlly ? allyMat : foeMat;
                Material shorts = track.IsAlly ? allyShorts : foeShorts;
                AddPart(actorGo.transform, "Legs", new Vector3(0f, 0.42f, 0f), new Vector3(0.32f, 0.84f, 0.18f), skinMat);
                AddPart(actorGo.transform, "Shorts", new Vector3(0f, 0.88f, 0f), new Vector3(0.40f, 0.32f, 0.22f), shorts);
                AddPart(actorGo.transform, "Torso", new Vector3(0f, 1.32f, 0f), new Vector3(0.42f, 0.56f, 0.22f), jersey);
                AddPart(actorGo.transform, "Head", new Vector3(0f, 1.74f, 0f), new Vector3(0.24f, 0.24f, 0.24f), skinMat);

                actorTransforms[track.Id] = actorGo.transform;
            }
        }

        private void SyncActors()
        {
            if (activeSession == null) return;
            double actorTime = tmacCampaign != null ? tmacCampaign.StageElapsedSeconds : activeSession.ElapsedSeconds;
            activeSession.SampleAllActorsAt(actorTime, sampledPoses);
            Vector3 hoopPos = new Vector3(0f, 0f, TrainingGymConfig.HoopCenter.z);
            foreach (var kv in sampledPoses)
            {
                if (!actorTransforms.TryGetValue(kv.Key, out var tr) || tr == null) continue;
                Vector3 p = new Vector3((float)kv.Value.x, 0f, (float)kv.Value.z);
                tr.position = p;
                Vector3 look = hoopPos - p;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    tr.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }
        }

        private void ClearActors()
        {
            actorTransforms.Clear();
            if (actorsRoot != null)
            {
                if (Application.isPlaying) Destroy(actorsRoot);
                else DestroyImmediate(actorsRoot);
                actorsRoot = null;
            }
        }

        private static void AddPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;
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
            TmacCampaignPhase.Won => LastShotPhase.GameWinner,
            TmacCampaignPhase.Missed => LastShotPhase.MissedShot,
            TmacCampaignPhase.TimedOut => LastShotPhase.BuzzerExpired,
            _ => LastShotPhase.Idle
        };

        private void OnDestroy() => ClearActors();
    }
}
