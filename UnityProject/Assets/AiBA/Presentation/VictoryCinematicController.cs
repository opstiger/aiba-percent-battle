using System;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// NIGHT-07 · 1:1 port of frozen Web src/presentation/win-cinematic.js & src/rendering/effects.js (startConfetti):
    /// - 4.2s celebratory Victory Orbit camera sweep around shooter & hoop (skippable on tap)
    /// - 280-piece multi-color fluttering 3D confetti shower across the court
    /// - S / A / B / C Rank Stamp & accuracy/streak badge evaluation for end-of-run scorecard (F26 + F27).
    /// </summary>
    public sealed class VictoryCinematicController : MonoBehaviour
    {
        private ParticleSystem confettiPs;
        private Material confettiMat;
        private bool built;

        private bool isPlayingCinematic;
        private float cinematicTime;
        private float cinematicDuration = 4.2f;
        private Vector3 orbitFocus;
        private Vector3 savedCamPos;
        private Quaternion savedCamRot;
        private bool hasSavedCamera;
        private bool isPaused;

        public bool IsPlaying => isPlayingCinematic;

        private static readonly Color[] ConfettiColors =
        {
            new Color(1.00f, 0.82f, 0.16f, 1f), // Championship Gold
            new Color(0.96f, 0.24f, 0.28f, 1f), // Finals Crimson
            new Color(0.24f, 0.72f, 1.00f, 1f), // Arena Sky
            new Color(0.24f, 0.92f, 0.52f, 1f), // Swish Emerald
            new Color(0.76f, 0.36f, 0.98f, 1f), // Showtime Purple
            new Color(0.98f, 0.98f, 0.96f, 1f)  // Crisp White
        };

        /// <summary>
        /// 1:1 port of Web src/recorder.js:101-125 weighted metricScore (0..100) and 7-tier rank ladder:
        /// accuracy*0.34 + streak*0.17 + pace*0.16 + clutch*0.23 + diff*0.10 -> 7 tiers.
        /// </summary>
        public static (string rank, Color badgeColor, string title) EvaluateRankStamp(int score, int makes, int attempts, int bestStreak)
        {
            float acc01 = attempts > 0 ? Mathf.Clamp01((float)makes / attempts) : 0f;
            float streak01 = Mathf.Clamp01(bestStreak / 8f);
            float pace01 = Mathf.Clamp01(attempts / 20f);
            float clutch01 = Mathf.Clamp01(score / 32f);
            float diff01 = 0.72f;
            float metric = (acc01 * 0.34f + streak01 * 0.17f + pace01 * 0.16f + clutch01 * 0.23f + diff01 * 0.10f) * 100f;

            if (metric >= 92f) return ("S+", new Color(1.000f, 0.843f, 0.000f), "LEGENDARY · 传奇");
            if (metric >= 84f) return ("S",  new Color(0.851f, 0.882f, 0.906f), "ELITE · 精英");
            if (metric >= 74f) return ("A",  new Color(0.780f, 0.537f, 0.271f), "STEADY · 稳定");
            if (metric >= 64f) return ("B+", new Color(0.725f, 0.435f, 0.220f), "HOT HAND · 热手");
            if (metric >= 52f) return ("B",  new Color(0.498f, 0.839f, 0.910f), "ROOKIE · 新兵");
            if (metric >= 38f) return ("C",  new Color(0.557f, 0.588f, 0.616f), "GRINDER · 加练");
            return ("D", new Color(0.400f, 0.420f, 0.439f), "ASH · 灰色地带");
        }

        public void TriggerVictory(Vector3 focusWorldPos, bool isChampionshipWin = true)
        {
            EnsureBuilt();
            orbitFocus = focusWorldPos + Vector3.up * 1.65f;
            cinematicDuration = isChampionshipWin ? 4.4f : 2.6f;
            cinematicTime = 0f;
            isPlayingCinematic = true;
            isPaused = false;

            Camera cam = Camera.main;
            if (cam != null && !hasSavedCamera)
            {
                savedCamPos = cam.transform.position;
                savedCamRot = cam.transform.rotation;
                hasSavedCamera = true;
            }

            EmitConfettiBurst(isChampionshipWin ? 260 : 120, focusWorldPos);
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
            if (!built || confettiPs == null) return;
            if (paused) confettiPs.Pause(true);
            else if (isPlayingCinematic) confettiPs.Play(true);
        }

        public void StopAndReset()
        {
            isPlayingCinematic = false;
            cinematicTime = 0f;
            isPaused = false;
            if (hasSavedCamera && Camera.main != null)
            {
                Camera.main.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
                hasSavedCamera = false;
            }
            if (built && confettiPs != null)
                confettiPs.Clear(true);
        }

        private void LateUpdate()
        {
            if (!isPlayingCinematic || isPaused) return;
            cinematicTime += Time.deltaTime;
            if (cinematicTime >= cinematicDuration)
            {
                StopAndReset();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            // Heroic 42-degree orbit sweep rising gently from low angle (win-cinematic.js)
            float u = Mathf.Clamp01(cinematicTime / cinematicDuration);
            float ease = u * u * (3f - 2f * u);
            float angleRad = Mathf.Lerp(-0.36f, 0.38f, ease);
            float dist = Mathf.Lerp(5.8f, 7.6f, ease);
            float height = Mathf.Lerp(1.65f, 3.25f, ease);

            Vector3 camPos = orbitFocus + new Vector3(Mathf.Sin(angleRad) * dist, height - 1.65f, Mathf.Cos(angleRad) * dist);
            cam.transform.position = camPos;
            cam.transform.LookAt(orbitFocus, Vector3.up);
        }

        private void EmitConfettiBurst(int count, Vector3 center)
        {
            if (confettiPs == null) return;
            for (int i = 0; i < count; i++)
            {
                float x = center.x + UnityEngine.Random.Range(-7.5f, 7.5f);
                float y = UnityEngine.Random.Range(5.5f, 11.5f);
                float z = center.z + UnityEngine.Random.Range(-8.5f, 4.5f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(x, y, z),
                    velocity = new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(-1.2f, 1.8f), UnityEngine.Random.Range(-1.4f, 1.4f)),
                    startSize = UnityEngine.Random.Range(0.09f, 0.19f),
                    startLifetime = UnityEngine.Random.Range(2.8f, 4.6f),
                    startColor = ConfettiColors[i % ConfettiColors.Length],
                    rotation = UnityEngine.Random.Range(0f, 360f),
                    angularVelocity = UnityEngine.Random.Range(-280f, 280f)
                };
                confettiPs.Emit(ep, 1);
            }
        }

        private void EnsureBuilt()
        {
            if (built) return;
            var go = new GameObject("VictoryConfettiEmitter");
            go.transform.SetParent(transform, false);
            confettiPs = go.AddComponent<ParticleSystem>();
            var main = confettiPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.22f;
            main.maxParticles = 400;
            var emission = confettiPs.emission;
            emission.enabled = false;
            var noise = confettiPs.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 0.8f;

            Shader sh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                        ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                        ?? Shader.Find("Sprites/Default");
            confettiMat = new Material(sh);
            // Soft rounded-rect Alpha — confetti chips must not render as opaque square plates.
            ParticleSoftTextureUtil.BindSoftAdditive(confettiMat, ParticleSoftTextureUtil.SharedSoftRect64);
            var ren = confettiPs.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = confettiMat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            built = true;
        }

        private void OnDestroy()
        {
            if (confettiMat != null) Destroy(confettiMat);
        }
    }
}
