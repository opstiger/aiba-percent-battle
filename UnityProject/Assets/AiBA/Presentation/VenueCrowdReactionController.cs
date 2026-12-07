using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum CrowdReactionState
    {
        Idle = 0,
        Cheer = 1,
        Miss = 2,
        Paused = 3
    }

    /// <summary>
    /// AGY-S12 · Zero-extra-draw-call reactive crowd controller for A+ indoor/theater90s/outdoor venues.
    /// Drives existing batched spectator tier meshes (_Baked*) and courtside fans/cheerleaders/mascots
    /// with distinct readable reactions for Make (staggered stand-up cheer wave), Miss (slump/groan sway),
    /// Pause (freeze), and Venue Switch / Restart (exact 0.000mm rest-pose restoration).
    /// </summary>
    public sealed class VenueCrowdReactionController : MonoBehaviour
    {
        private struct CrowdTierNode
        {
            public Transform transform;
            public Vector3 restLocalPos;
            public Quaternion restLocalRot;
            public Vector3 restLocalScale;
            public float waveDelay;
            public float phase;
            public float bounceScale;
        }

        private readonly List<CrowdTierNode> crowdNodes = new List<CrowdTierNode>(64);

        private CrowdReactionState state = CrowdReactionState.Idle;
        private CrowdReactionState stateBeforePause = CrowdReactionState.Idle;
        private float elapsedSeconds;
        private float reactionTimer;
        private float reactionDuration;
        private float reactionIntensity;
        private int currentStreak;
        private bool isBound;

        public CrowdReactionState CurrentState => state;
        public int BoundCrowdBatchCount => crowdNodes.Count;
        public float ReactionTimer => reactionTimer;

        public void AttachToVenueRoot(GameObject venueRoot)
        {
            ResetOnSwitch();
            crowdNodes.Clear();
            isBound = false;
            if (venueRoot == null) return;

            int idx = 0;
            foreach (var r in venueRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name;
                string lower = n.ToLowerInvariant();

                // Skip floor, court lines, hoops, sky, banners, boards, and lights
                if (lower.Contains("courtfloor") || lower.Contains("courtline") || lower.Contains("rim") ||
                    lower.Contains("backboard") || lower.Contains("sky") || lower.Contains("banner") ||
                    lower.Contains("light") || lower.Contains("haze") || lower.Contains("beam"))
                    continue;

                bool isBakedCrowd = lower.Contains("_baked") && !lower.Contains("chain") && !lower.Contains("bolt") && !lower.Contains("spruce");
                bool isNamedFan = lower.Contains("crowd") || lower.Contains("spectator") || lower.Contains("cheer") ||
                                  lower.Contains("mascot") || lower.Contains("vip") || lower.Contains("fan");

                if (!isBakedCrowd && !isNamedFan) continue;

                // Ensure it sits in stands/courtside (outside playable court floor y <= 0.05)
                var b = r.bounds;
                if (b.max.y < 0.35f) continue;

                Transform t = r.transform;
                float radialDist = new Vector2(b.center.x, b.center.z + 2f).magnitude;
                crowdNodes.Add(new CrowdTierNode
                {
                    transform = t,
                    restLocalPos = t.localPosition,
                    restLocalRot = t.localRotation,
                    restLocalScale = t.localScale,
                    waveDelay = Mathf.Clamp((radialDist - 8f) * 0.025f, 0f, 0.45f) + (idx % 5) * 0.04f,
                    phase = idx * 0.61f + 0.17f,
                    bounceScale = isNamedFan ? 1.25f : 1.0f
                });
                idx++;
            }

            isBound = crowdNodes.Count > 0;
        }

        public void TriggerMake(int streak = 1, bool isClutch = false)
        {
            currentStreak = Mathf.Max(1, streak);
            state = CrowdReactionState.Cheer;
            stateBeforePause = CrowdReactionState.Cheer;
            reactionDuration = isClutch ? 2.85f : 2.35f;
            reactionTimer = reactionDuration;
            reactionIntensity = Mathf.Clamp(0.85f + (currentStreak - 1) * 0.14f + (isClutch ? 0.30f : 0f), 0.85f, 1.45f);
        }

        public void TriggerMiss()
        {
            currentStreak = 0;
            state = CrowdReactionState.Miss;
            stateBeforePause = CrowdReactionState.Miss;
            reactionDuration = 1.35f;
            reactionTimer = reactionDuration;
            reactionIntensity = 1.0f;
        }

        public void SetPaused(bool paused)
        {
            if (paused)
            {
                if (state != CrowdReactionState.Paused)
                {
                    stateBeforePause = state;
                    state = CrowdReactionState.Paused;
                }
            }
            else if (state == CrowdReactionState.Paused)
            {
                state = stateBeforePause;
            }
        }

        public void ResetOnSwitch()
        {
            state = CrowdReactionState.Idle;
            stateBeforePause = CrowdReactionState.Idle;
            reactionTimer = 0f;
            reactionDuration = 0f;
            reactionIntensity = 0f;
            currentStreak = 0;
            elapsedSeconds = 0f;
            RestoreAllRestTransforms();
        }

        private void Update()
        {
            if (!isBound || state == CrowdReactionState.Paused) return;
            StepTime(Time.deltaTime);
        }

        /// <summary>
        /// Deterministic time-stepping API for both Play Mode and automated EditMode verification/capture.
        /// </summary>
        public void StepTime(float dt)
        {
            if (!isBound || state == CrowdReactionState.Paused || dt <= 0f) return;
            elapsedSeconds += dt;

            if (reactionTimer > 0f)
            {
                reactionTimer = Mathf.Max(0f, reactionTimer - dt);
                if (reactionTimer <= 0.0001f)
                {
                    state = CrowdReactionState.Idle;
                    stateBeforePause = CrowdReactionState.Idle;
                }
            }

            float reactionAge = reactionDuration > 0f ? (reactionDuration - reactionTimer) : 0f;

            for (int i = 0; i < crowdNodes.Count; i++)
            {
                var node = crowdNodes[i];
                if (node.transform == null) continue;

                // Baseline organic breathing sway
                float idleY = Mathf.Sin(elapsedSeconds * 1.85f + node.phase) * 0.012f;
                float yOffset = idleY;
                float xOffset = 0f;
                float scaleYMult = 1f;

                if (state == CrowdReactionState.Cheer && reactionDuration > 0f)
                {
                    float localAge = Mathf.Max(0f, reactionAge - node.waveDelay);
                    float localNorm = Mathf.Clamp01(localAge / Mathf.Max(0.25f, reactionDuration - node.waveDelay));
                    float env = Mathf.Sin(localNorm * Mathf.PI) * Mathf.Exp(-localNorm * 0.85f);
                    float bounce = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(localAge * 9.5f + node.phase));
                    yOffset += env * bounce * 0.24f * reactionIntensity * node.bounceScale;
                    scaleYMult = 1f + env * 0.055f * reactionIntensity;
                }
                else if (state == CrowdReactionState.Miss && reactionDuration > 0f)
                {
                    float localNorm = Mathf.Clamp01(reactionAge / reactionDuration);
                    float env = Mathf.Sin(localNorm * Mathf.PI);
                    // Distinct slump down + disappointed side-to-side head/shoulder sway
                    yOffset -= env * 0.065f * node.bounceScale;
                    xOffset = env * Mathf.Sin(reactionAge * 7.2f + node.phase) * 0.045f * node.bounceScale;
                    scaleYMult = 1f - env * 0.032f;
                }

                node.transform.localPosition = node.restLocalPos + new Vector3(xOffset, yOffset, 0f);
                node.transform.localScale = new Vector3(node.restLocalScale.x, node.restLocalScale.y * scaleYMult, node.restLocalScale.z);
            }
        }

        private void RestoreAllRestTransforms()
        {
            for (int i = 0; i < crowdNodes.Count; i++)
            {
                var n = crowdNodes[i];
                if (n.transform == null) continue;
                n.transform.localPosition = n.restLocalPos;
                n.transform.localRotation = n.restLocalRot;
                n.transform.localScale = n.restLocalScale;
            }
        }

        private void OnDisable()
        {
            RestoreAllRestTransforms();
        }
    }
}
