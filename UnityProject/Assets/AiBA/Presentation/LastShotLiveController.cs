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
    public sealed class LastShotLiveController : MonoBehaviour
    {
        private readonly Dictionary<string, Transform> actorTransforms = new();
        private readonly Dictionary<string, CourtPoint> sampledPoses = new();
        private GameObject actorsRoot;
        private int challengeIndex;
        private LastShotSession activeSession;
        private bool isActive;

        public bool IsActive => isActive;
        public int ChallengeIndex => challengeIndex;
        public LastShotSession Session => activeSession;
        public string ActiveChallengeTitle => LastShotSession.AllChallenges[challengeIndex].Title;

        public void SelectNextChallenge()
        {
            challengeIndex = (challengeIndex + 1) % LastShotSession.AllChallenges.Length;
            if (isActive) BeginChallenge(challengeIndex);
        }

        public void BeginChallenge(int index = -1)
        {
            if (index >= 0) challengeIndex = ((index % LastShotSession.AllChallenges.Length) + LastShotSession.AllChallenges.Length) % LastShotSession.AllChallenges.Length;
            ClearActors();

            var cfg = LastShotSession.AllChallenges[challengeIndex];
            activeSession = new LastShotSession(cfg);
            activeSession.Start();
            isActive = true;

            SpawnActors(cfg);
            SyncActors();
        }

        public void StopAndClear()
        {
            isActive = false;
            activeSession = null;
            ClearActors();
        }

        public void OnChargePressed()
        {
            if (!isActive || activeSession == null) return;
            if (activeSession.BeginCharge())
                IosHapticsBridge.Trigger(HapticCueKind.SweetSpotTick);
        }

        public void OnChargeReleased()
        {
            if (!isActive || activeSession == null) return;
            if (activeSession.ReleaseShot())
                IosHapticsBridge.Trigger(HapticCueKind.ReleaseSnap);
        }

        private void Update()
        {
            if (!isActive || activeSession == null) return;
            var prevPhase = activeSession.Phase;
            activeSession.Advance(Time.deltaTime);
            SyncActors();

            if (prevPhase != activeSession.Phase)
            {
                if (activeSession.Phase == LastShotPhase.GameWinner)
                {
                    IosHapticsBridge.Trigger(HapticCueKind.HeroCelebration);
                    FindFirstObjectByType<SpectatorCrowdInstanced>()?.TriggerCheerWave(1.0f);
                }
                else if (activeSession.Phase == LastShotPhase.MissedShot || activeSession.Phase == LastShotPhase.BuzzerExpired)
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
            activeSession.SampleAllActors(sampledPoses);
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

        private void OnDestroy() => ClearActors();
    }
}
