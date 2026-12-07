using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// AGY-S7 · Standalone dynamic atmosphere & mechanical gait controller for Howl's Walking Castle.
    /// Code-level port of frozen web v2.49.16 src/rendering/walking-castle.js:
    /// - 26 drifting alpine clouds (castleDriftingCloud, wind drift + vertical bob)
    /// - 4 mechanical legs (clawFoot / kneeJoint, 4-phase stance/swing gait cycle)
    /// - Chimney steam exhaust pulsation (risingChimneyExhaust)
    /// - Wind-driven pennants, bunting & torn canvas sway (gust harmonics)
    /// - Rusted chain net wind sway + TriggerNetSwish() shot-through impulse
    /// - Footstep deck heave/pitch/roll impulse query (renderWithDeckMotion)
    ///
    /// Integration entry points for Codex:
    ///   var ctrl = castleRoot.AddComponent<WalkingCastleAtmosphereController>();
    ///   ctrl.AttachToVenueRoot(castleRoot);
    ///   ctrl.StartAtmosphere();   // On venue enter / match start
    ///   ctrl.PauseAtmosphere();   // On pause menu
    ///   ctrl.StopAndReset();      // On venue exit (restores exact rest transforms)
    /// </summary>
    public sealed class WalkingCastleAtmosphereController : MonoBehaviour
    {
        private struct TransformRest
        {
            public Transform transform;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;
            public float phase;
            public float speed;
        }

        private readonly List<TransformRest> driftingClouds = new List<TransformRest>(32);
        private readonly List<TransformRest> clawFeet = new List<TransformRest>(8);
        private readonly List<TransformRest> kneeJoints = new List<TransformRest>(8);
        private readonly List<TransformRest> windCloth = new List<TransformRest>(16);
        private readonly List<TransformRest> chimneyPlumes = new List<TransformRest>(4);
        private readonly List<TransformRest> chainNets = new List<TransformRest>(4);

        [Header("Lifecycle")]
        [SerializeField] private bool autoStartOnEnable = true;
        [SerializeField] private bool reducedDeckMotion;

        [Header("Web walking-castle.js Gait Constants")]
        [SerializeField] private float stepTime = 4.6f;
        [SerializeField] private float stanceRatio = 0.62f;
        [SerializeField] private float strideMeters = 2.8f;
        [SerializeField] private float cloudDriftSpeed = 4.2f;

        private bool isBound;
        private bool isRunning;
        private float elapsedSeconds;
        private float netSwishEnergy;
        private AiBA.Bootstrap.TrainingGymRackRushDriver liveDriver;
        private long observedRunId;

        public bool IsRunning => isRunning;
        public float ElapsedSeconds => elapsedSeconds;
        public int CloudCount => driftingClouds.Count;
        public int LegJointCount => clawFeet.Count + kneeJoints.Count;
        public int WindClothCount => windCloth.Count;
        public int SteamPlumeCount => chimneyPlumes.Count;
        public int ChainNetCount => chainNets.Count;

        private void OnEnable()
        {
            if (!isBound) AttachToVenueRoot(gameObject);
            if (autoStartOnEnable) StartAtmosphere();
        }

        private void Start()
        {
            liveDriver = FindFirstObjectByType<AiBA.Bootstrap.TrainingGymRackRushDriver>();
        }

        public void SetPaused(bool paused)
        {
            if (paused) PauseAtmosphere();
            else StartAtmosphere();
        }

        public void ResetOnSwitch() => StopAndReset();

        private void OnDisable()
        {
            PauseAtmosphere();
        }

        public void AttachToVenueRoot(GameObject castleRoot)
        {
            if (castleRoot == null) return;
            driftingClouds.Clear();
            clawFeet.Clear();
            kneeJoints.Clear();
            windCloth.Clear();
            chimneyPlumes.Clear();
            chainNets.Clear();

            int cloudIdx = 0;
            int footIdx = 0;
            int kneeIdx = 0;
            int clothIdx = 0;

            foreach (Transform t in castleRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.IndexOf("castleDriftingCloud", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    driftingClouds.Add(CaptureRest(t, cloudIdx * 1.74f + 0.31f, cloudDriftSpeed * (0.75f + (cloudIdx % 5) * 0.12f)));
                    cloudIdx++;
                }
                else if (n.IndexOf("clawFoot", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // 4-leg diagonal walking gait phases: 0.0, 0.5, 0.25, 0.75
                    float[] gaitPhases = { 0.0f, 0.50f, 0.25f, 0.75f };
                    clawFeet.Add(CaptureRest(t, gaitPhases[footIdx % 4], 1f));
                    footIdx++;
                }
                else if (n.IndexOf("kneeJoint", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    float[] gaitPhases = { 0.0f, 0.50f, 0.25f, 0.75f };
                    kneeJoints.Add(CaptureRest(t, gaitPhases[kneeIdx % 4], 1f));
                    kneeIdx++;
                }
                else if (n.IndexOf("risingChimneyExhaust", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chimneyPlumes.Add(CaptureRest(t, 0.4f, 1f));
                }
                else if (n.IndexOf("windPennant", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("castleBunting", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("castleTornCanvas", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("castleOuterPennants", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    windCloth.Add(CaptureRest(t, clothIdx * 0.73f + 0.8f, 1f));
                    clothIdx++;
                }
                else if (n.IndexOf("rustedBasketChain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("diamondRopeNet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chainNets.Add(CaptureRest(t, 0.25f, 1f));
                }
            }

            isBound = true;
        }

        public void StartAtmosphere()
        {
            if (!isBound) AttachToVenueRoot(gameObject);
            isRunning = true;
        }

        public void PauseAtmosphere()
        {
            isRunning = false;
        }

        public void StopAndReset()
        {
            isRunning = false;
            elapsedSeconds = 0f;
            netSwishEnergy = 0f;
            RestoreGroup(driftingClouds);
            RestoreGroup(clawFeet);
            RestoreGroup(kneeJoints);
            RestoreGroup(chimneyPlumes);
            RestoreGroup(windCloth);
            RestoreGroup(chainNets);
        }

        public void TriggerNetSwish(float intensity = 1f)
        {
            netSwishEnergy = Mathf.Clamp(netSwishEnergy + Mathf.Abs(intensity), 0f, 1.5f);
        }

        /// <summary>
        /// Exact port of walking-castle.js:2407-2419 renderWithDeckMotion().
        /// Camera controller can optionally query this per-frame for subtle footstep heave/pitch/roll.
        /// </summary>
        public void EvaluateDeckMotionOffset(out float heaveMeters, out float pitchRad, out float rollRad)
        {
            heaveMeters = 0f;
            pitchRad = 0f;
            rollRad = 0f;
            if (!isRunning || reducedDeckMotion) return;

            float[] phases = { 0.0f, 0.50f, 0.25f, 0.75f };
            float[] sides = { -1f, 1f, -1f, 1f };
            float[] zSigns = { -1f, -1f, 1f, 1f };

            for (int i = 0; i < 4; i++)
            {
                float p = Mathf.Repeat(elapsedSeconds / stepTime + phases[i], 1f);
                float age = p * stepTime;
                if (age >= 0.46f) continue;

                float attack = SmoothStep(0f, 0.065f, age);
                float decay = 1f - SmoothStep(0.30f, 0.46f, age);
                float pulse = attack * decay * Mathf.Exp(-age * 7f) * Mathf.Cos(age * 15f);
                heaveMeters -= pulse * (zSigns[i] < 0f ? 0.16f : 0.145f);
                pitchRad -= zSigns[i] * pulse * 0.004f;
                rollRad -= sides[i] * pulse * 0.006f;
            }
        }

        private void Update()
        {
            if (liveDriver != null)
            {
                long runId = liveDriver.Session != null ? liveDriver.Session.Current.runId : 0;
                if (runId != observedRunId)
                {
                    StopAndReset();
                    observedRunId = runId;
                }
                SetPaused(liveDriver.IsInMenu || liveDriver.IsGameplayPaused);
            }
            if (!isRunning) return;
            StepTime(Time.deltaTime);
        }

        /// <summary>
        /// Deterministic time-stepping API (also usable from EditMode / automated video capture).
        /// </summary>
        public void StepTime(float deltaTime)
        {
            if (!isBound || !isRunning || deltaTime <= 0f) return;
            elapsedSeconds += deltaTime;
            float t = elapsedSeconds;

            // 1. Drifting alpine cloud sea (walking-castle.js:666-674)
            for (int i = 0; i < driftingClouds.Count; i++)
            {
                var c = driftingClouds[i];
                if (c.transform == null) continue;
                float driftX = Mathf.Repeat(c.localPosition.x + t * c.speed + 420f, 840f) - 420f;
                float bobY = Mathf.Sin(t * 0.083f + c.phase) * 3.1f;
                c.transform.localPosition = new Vector3(driftX, c.localPosition.y + bobY, c.localPosition.z);
            }

            // 2. Mechanical legs 4-phase walking gait (walking-castle.js:2369-2403)
            for (int i = 0; i < clawFeet.Count; i++)
            {
                var f = clawFeet[i];
                if (f.transform == null) continue;
                EvaluateLegCycle(t, f.phase, out float zOff, out float lift);
                f.transform.localPosition = f.localPosition + new Vector3(0f, lift, zOff);
                f.transform.localRotation = f.localRotation * Quaternion.Euler(-lift * 9.5f, 0f, 0f);
            }
            for (int i = 0; i < kneeJoints.Count; i++)
            {
                var k = kneeJoints[i];
                if (k.transform == null) continue;
                EvaluateLegCycle(t, k.phase, out float zOff, out float lift);
                k.transform.localPosition = k.localPosition + new Vector3(0f, lift * 0.55f, zOff * 0.50f);
                k.transform.localRotation = k.localRotation * Quaternion.Euler(zOff * 3.8f, 0f, 0f);
            }

            // 3. Rising chimney steam exhaust pulsation
            for (int i = 0; i < chimneyPlumes.Count; i++)
            {
                var s = chimneyPlumes[i];
                if (s.transform == null) continue;
                float puff = 0.5f + 0.5f * Mathf.Sin(t * 2.1f + s.phase);
                float drift = Mathf.Sin(t * 0.85f + s.phase) * 0.45f;
                s.transform.localPosition = s.localPosition + new Vector3(drift, puff * 0.35f, drift * 0.5f);
                s.transform.localScale = new Vector3(
                    s.localScale.x * (0.96f + 0.09f * puff),
                    s.localScale.y * (0.95f + 0.12f * puff),
                    s.localScale.z * (0.96f + 0.09f * puff));
            }

            // 4. Wind-driven pennants & bunting (walking-castle.js:2534)
            float gust = 0.90f + 0.24f * Mathf.Sin(t * 1.46f) + 0.17f * Mathf.Sin(t * 0.72f + 2.8f);
            for (int i = 0; i < windCloth.Count; i++)
            {
                var w = windCloth[i];
                if (w.transform == null) continue;
                float flutter = Mathf.Sin(t * 5.1f + w.phase) * 3.2f * gust;
                w.transform.localRotation = w.localRotation * Quaternion.Euler(flutter * 0.45f, flutter * 0.35f, flutter);
            }

            // 5. Rusted chain net wind sway + shot-through swish impulse
            if (netSwishEnergy > 0.001f)
                netSwishEnergy = Mathf.Max(0f, netSwishEnergy - deltaTime * 2.4f);
            for (int i = 0; i < chainNets.Count; i++)
            {
                var net = chainNets[i];
                if (net.transform == null) continue;
                float windAngle = Mathf.Sin(t * 2.6f + net.phase) * 1.6f * gust;
                float swishAngle = Mathf.Sin(t * 18f) * 9.5f * netSwishEnergy;
                net.transform.localRotation = net.localRotation * Quaternion.Euler(swishAngle, 0f, windAngle + swishAngle * 0.4f);
            }
        }

        private void EvaluateLegCycle(float t, float phase, out float zOffset, out float liftY)
        {
            float p = Mathf.Repeat(t / stepTime + phase, 1f);
            if (p < stanceRatio)
            {
                zOffset = strideMeters * (p / stanceRatio - 0.5f);
                liftY = 0f;
            }
            else
            {
                float swing = (p - stanceRatio) / (1f - stanceRatio);
                float reach = SmoothStep(0.08f, 0.91f, swing);
                zOffset = strideMeters * (0.5f - reach);
                liftY = SmoothStep(0f, 0.39f, swing) * (1f - SmoothStep(0.54f, 1f, swing)) * 1.85f;
            }
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float u = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return u * u * (3f - 2f * u);
        }

        private static TransformRest CaptureRest(Transform t, float phase, float speed)
        {
            return new TransformRest
            {
                transform = t,
                localPosition = t.localPosition,
                localRotation = t.localRotation,
                localScale = t.localScale,
                phase = phase,
                speed = speed
            };
        }

        private static void RestoreGroup(List<TransformRest> group)
        {
            for (int i = 0; i < group.Count; i++)
            {
                var item = group[i];
                if (item.transform == null) continue;
                item.transform.localPosition = item.localPosition;
                item.transform.localRotation = item.localRotation;
                item.transform.localScale = item.localScale;
            }
        }
    }
}
