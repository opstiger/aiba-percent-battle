using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-25 · Exclusive gameplay-ball wet-film highlight + hot-leather rim look.
    /// Composes with GRK-01 <see cref="TianshanWeatherController"/> Wet/Rain by synthesizing
    /// Web <c>meadow-weather.js</c> <c>ballWetness</c> (does NOT invent a second rain system).
    /// Streak ≥ 3 → slight reddish leather rim (MPB emission + Cull-Front shell).
    /// Does NOT replace the ball mesh / diameter (PIT-06 VisualDiameter 0.2496m).
    /// Does NOT rewrite GRK-04 trail or dual-mount GRK-13 player aura (PIT-04).
    /// Auto-mounts via RuntimeInitialize; pause via IsGameplayPaused || IsInMenu (PIT-02).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallWetHeatLookController : MonoBehaviour
    {
        public const float BaseGloss = 0.32f; // Web dry roughness 0.68 → smoothness 0.32 (U-LOOK-01)
        public const float WetGlossMax = 0.88f;
        public const float BaseMetallic = 0f;
        public const float WetMetallicMax = 0.08f;
        public const int HeatStreakGate = 3;
        public const float VisualDiameter = BasketballFactory.VisualDiameter; // 0.2496m — never mutate
        public const string WebBaseline = "71d3509 / v2.49.16 meadow-weather.js ballWetness + leather wetSpec";

        private static readonly int IdColor = Shader.PropertyToID("_Color");
        private static readonly int IdGlossiness = Shader.PropertyToID("_Glossiness");
        private static readonly int IdSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int IdMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int IdEmission = Shader.PropertyToID("_EmissionColor");

        private static readonly Color DryLeather = Color.white;
        private static readonly Color WetLeatherTint = new Color(0.86f, 0.90f, 0.94f, 1f);
        private static readonly Color HotEmission = new Color(0.62f, 0.14f, 0.04f, 1f);
        private static readonly Color WetSheenEmission = new Color(0.10f, 0.16f, 0.22f, 1f);
        private static readonly Color RimShellColor = new Color(1f, 0.34f, 0.10f, 0.38f);

        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private TianshanWeatherController weather;
        private MaterialPropertyBlock block;
        private readonly List<Renderer> boundBalls = new List<Renderer>(8);
        private readonly List<Transform> rimShells = new List<Transform>(8);
        private Material rimShellMat;
        private bool emissionKeywordArmed;
        private bool lastPaused;
        private float ballWetness;
        private float forcedBallWetness = -1f;
        private float forcedRain = -1f;
        private float forcedWet = -1f;
        private int streak;
        private bool streakForced;
        private bool verifyForcedActive;
        private float rescanAcc;
        private int applyCount;

        private MaterialPropertyBlock Block => block ??= new MaterialPropertyBlock();

        public float BallWetness => ballWetness;
        public float LastRainRead { get; private set; }
        public float LastWetRead { get; private set; }
        public int CurrentStreak => streak;
        public bool IsHeatActive => streak >= HeatStreakGate;
        public bool IsWetActive => ballWetness > 0.04f;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public int BoundBallCount => boundBalls.Count;
        public int ApplyCount => applyCount;
        public bool EmissionKeywordArmed => emissionKeywordArmed;
        public int RimShellCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < rimShells.Count; i++)
                    if (rimShells[i] != null && rimShells[i].gameObject.activeSelf) n++;
                return n;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<BallWetHeatLookController>() != null) return;
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver != null)
            {
                driver.gameObject.AddComponent<BallWetHeatLookController>();
                return;
            }

            var host = new GameObject("BallWetHeatLookController");
            DontDestroyOnLoad(host);
            host.AddComponent<BallWetHeatLookController>();
        }

        private void Awake()
        {
            ResolveRefs();
            ArmEmissionKeywordOnce();
        }

        private void OnEnable()
        {
            ResolveRefs();
            rescanAcc = 99f;
        }

        private void OnDestroy()
        {
            ClearLooks(destroyShells: true);
            if (rimShellMat != null)
            {
                if (Application.isPlaying) Destroy(rimShellMat);
                else DestroyImmediate(rimShellMat);
                rimShellMat = null;
            }
        }

        private void LateUpdate()
        {
            if (verifyForcedActive)
            {
                // Verifier drives SetStreak / Force* + EditorCapturePump; still reassert MPB.
                ApplyLooks(Time.deltaTime, advanceWet: !lastPaused);
                return;
            }

            ResolveRefs();
            SyncPause();
            SyncStreakFromDriver();

            float dt = Time.deltaTime;
            if (!lastPaused)
            {
                StepBallWetness(dt);
                rescanAcc += dt;
                if (rescanAcc >= 0.35f)
                {
                    rescanAcc = 0f;
                    RescanBalls();
                }
            }

            ApplyLooks(dt, advanceWet: false);
        }

        /// <summary>Verifier / editor: bind one ball and freeze driver polling.</summary>
        public void ForceActivateForVerify(Renderer ballRenderer)
        {
            verifyForcedActive = true;
            lastPaused = false;
            ForceBindBall(ballRenderer);
            SetPaused(false);
        }

        public void ForceBindBall(Renderer ballRenderer)
        {
            boundBalls.Clear();
            if (ballRenderer != null)
                boundBalls.Add(ballRenderer);
            EnsureRimShellCount();
            applyCount = 0;
        }

        /// <summary>Verifier override: &lt;0 clears and resumes GRK-01-derived ballWetness.</summary>
        public void ForceBallWetness(float wet01)
        {
            forcedBallWetness = wet01;
            if (wet01 >= 0f)
                ballWetness = Mathf.Clamp01(wet01);
        }

        public void ForceRainWetReads(float rain01, float wet01)
        {
            forcedRain = rain01;
            forcedWet = wet01;
        }

        public void ClearForceWet()
        {
            forcedBallWetness = -1f;
            forcedRain = -1f;
            forcedWet = -1f;
        }

        public void SetStreak(int nextStreak)
        {
            streakForced = true;
            streak = Mathf.Max(0, nextStreak);
        }

        public void ClearForcedStreak()
        {
            streakForced = false;
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
        }

        public void ResetOnSwitch()
        {
            ballWetness = 0f;
            streak = 0;
            streakForced = false;
            ClearForceWet();
            ClearLooks(destroyShells: true);
            boundBalls.Clear();
            rescanAcc = 99f;
        }

        /// <summary>Editor capture helper: advance wet synth + reassert looks without relying on playmode dt.</summary>
        public void EditorCapturePump(float dt)
        {
            if (!lastPaused)
                StepBallWetness(Mathf.Max(0.001f, dt));
            ApplyLooks(dt, advanceWet: false);
        }

        public float MeasureBoundBallDiameter(int index = 0)
        {
            if (index < 0 || index >= boundBalls.Count || boundBalls[index] == null)
                return -1f;
            var t = boundBalls[index].transform;
            // Mesh is unit diameter; world diameter ≈ max axis lossyScale.
            var s = t.lossyScale;
            return Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        }

        private void ResolveRefs()
        {
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (venueManager == null)
                venueManager = FindFirstObjectByType<VenuePresetManager>();
            if (weather == null)
                weather = FindFirstObjectByType<TianshanWeatherController>();
        }

        private void SyncPause()
        {
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused)
                lastPaused = paused;
        }

        private void SyncStreakFromDriver()
        {
            if (streakForced || liveDriver == null) return;
            int next = 0;
            try
            {
                if (liveDriver.HotHand != null)
                    next = liveDriver.HotHand.CurrentStreak;
            }
            catch { /* ignore */ }
            try
            {
                if (liveDriver.Session != null)
                    next = Mathf.Max(next, liveDriver.Session.CurrentStreak);
            }
            catch { /* ignore */ }
            streak = Mathf.Max(0, next);
        }

        private void StepBallWetness(float step)
        {
            if (forcedBallWetness >= 0f)
            {
                ballWetness = Mathf.Clamp01(forcedBallWetness);
                LastRainRead = forcedRain >= 0f ? forcedRain : LastRainRead;
                LastWetRead = forcedWet >= 0f ? forcedWet : LastWetRead;
                return;
            }

            float rain = 0f;
            float wet = 0f;
            bool flower = venueManager == null || venueManager.ActiveVenue == VenuePresetKind.FlowerCourt;

            if (forcedRain >= 0f || forcedWet >= 0f)
            {
                rain = Mathf.Clamp01(forcedRain >= 0f ? forcedRain : 0f);
                wet = Mathf.Clamp01(forcedWet >= 0f ? forcedWet : 0f);
                flower = true;
            }
            else if (flower && weather != null)
            {
                rain = Mathf.Clamp01(weather.Rain);
                wet = Mathf.Clamp01(weather.Wet);
            }

            LastRainRead = rain;
            LastWetRead = wet;

            if (!flower)
            {
                // Leave meadow → evaporate ball film (no second weather system).
                float dry = 1f - Mathf.Exp(-step * 0.85f);
                ballWetness = Mathf.Lerp(ballWetness, 0f, dry);
                return;
            }

            // meadow-weather.js: ballWetness = lerp(ballWetness, max(rain, wetness*0.71), 1-exp(-step*(rain>0.03?1.45:0.55)))
            float target = Mathf.Max(rain, wet * 0.71f);
            float rate = rain > 0.03f ? 1.45f : 0.55f;
            float a = 1f - Mathf.Exp(-step * rate);
            ballWetness = Mathf.Lerp(ballWetness, target, a);
        }

        private void RescanBalls()
        {
            boundBalls.Clear();

            // Prefer live flight ball(s) from GRK-04 gym hook / presenter — exclusive read, no rewrite.
            var hook = FindFirstObjectByType<BallStreakTrailGymHook>();
            if (hook != null)
            {
                if (hook.CurrentFlightBall != null)
                    TryAddBallRenderer(hook.CurrentFlightBall);
                if (hook.PresenterFlightBall != null)
                    TryAddBallRenderer(hook.PresenterFlightBall);
            }

            var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < filters.Length; i++)
            {
                var filter = filters[i];
                if (filter == null || filter.sharedMesh == null) continue;
                bool factoryMesh = filter.sharedMesh == BasketballFactory.SharedMesh;
                bool nameBall = filter.gameObject.name.IndexOf("ball", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!factoryMesh && !nameBall) continue;
                if (!factoryMesh && filter.sharedMesh.vertexCount > 600) continue;
                TryAddBallRenderer(filter.transform);
            }

            EnsureRimShellCount();
        }

        private void TryAddBallRenderer(Transform t)
        {
            if (t == null) return;
            Renderer r = t.GetComponent<MeshRenderer>();
            if (r == null) r = t.GetComponent<Renderer>();
            if (r == null) return;
            if (boundBalls.Contains(r)) return;
            // Skip our own rim shells.
            if (t.name.StartsWith("GRK25_HeatRimShell", System.StringComparison.Ordinal)) return;
            boundBalls.Add(r);
        }

        private void ApplyLooks(float dt, bool advanceWet)
        {
            if (advanceWet && !lastPaused)
                StepBallWetness(dt);

            float wet = Mathf.Clamp01(ballWetness);
            float heat = streak >= HeatStreakGate
                ? Mathf.Clamp01((streak - (HeatStreakGate - 1)) / 5f) // 3→~0.4, 5→0.8, 8→1
                : 0f;
            if (streak >= HeatStreakGate)
                heat = Mathf.Max(heat, 0.34f);

            EnsureRimShellCount();
            ArmEmissionKeywordOnce();

            for (int i = 0; i < boundBalls.Count; i++)
            {
                var r = boundBalls[i];
                if (r == null) continue;

                PushBallMpb(r, wet, heat);
                UpdateRimShell(i, r, heat);
            }

            applyCount++;
        }

        private void PushBallMpb(Renderer r, float wet, float heat)
        {
            var mpb = Block;
            mpb.Clear();
            r.GetPropertyBlock(mpb);

            // Wet film: darken leather slightly + raise gloss (Web wetSpec / aibaWetness path, Standard approx).
            Color col = Color.Lerp(DryLeather, WetLeatherTint, wet * 0.55f);
            col *= 1f - wet * 0.10f;
            // Hot leather warmth on albedo (slight).
            col = Color.Lerp(col, new Color(1f, 0.78f, 0.62f, 1f), heat * 0.22f);
            mpb.SetColor(IdColor, col);

            float gloss = Mathf.Lerp(BaseGloss, WetGlossMax, Mathf.SmoothStep(0.05f, 0.85f, wet));
            gloss = Mathf.Lerp(gloss, Mathf.Max(gloss, 0.62f), heat * 0.35f);
            mpb.SetFloat(IdGlossiness, gloss);
            mpb.SetFloat(IdSmoothness, gloss);
            mpb.SetFloat(IdMetallic, Mathf.Lerp(BaseMetallic, WetMetallicMax, wet));

            Color emission = Color.black;
            if (wet > 0.03f)
                emission += WetSheenEmission * (wet * 0.16f);
            if (heat > 0.01f)
                emission += HotEmission * (0.18f + 0.42f * heat);
            mpb.SetColor(IdEmission, emission);

            r.SetPropertyBlock(mpb);
        }

        private void EnsureRimShellCount()
        {
            while (rimShells.Count < boundBalls.Count)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "GRK25_HeatRimShell_" + rimShells.Count;
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = EnsureRimShellMat();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                rimShells.Add(go.transform);
            }
        }

        private Material EnsureRimShellMat()
        {
            if (rimShellMat != null) return rimShellMat;
            var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Diffuse");
            rimShellMat = new Material(shader)
            {
                name = "GRK25_HeatRimShellMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (rimShellMat.HasProperty("_Color"))
                rimShellMat.SetColor("_Color", RimShellColor);
            if (rimShellMat.HasProperty("_Glossiness"))
                rimShellMat.SetFloat("_Glossiness", 0.05f);
            if (rimShellMat.HasProperty("_Metallic"))
                rimShellMat.SetFloat("_Metallic", 0f);
            // Transparent additive-ish shell (Cull Front → rim silhouette without replacing ball mesh).
            rimShellMat.SetFloat("_Mode", 2f);
            rimShellMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            rimShellMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            rimShellMat.SetInt("_ZWrite", 0);
            rimShellMat.DisableKeyword("_ALPHATEST_ON");
            rimShellMat.EnableKeyword("_ALPHABLEND_ON");
            rimShellMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            rimShellMat.renderQueue = 3000;
            rimShellMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Front);
            if (rimShellMat.HasProperty("_EmissionColor"))
            {
                rimShellMat.EnableKeyword("_EMISSION");
                rimShellMat.SetColor("_EmissionColor", HotEmission * 0.45f);
            }
            return rimShellMat;
        }

        private void UpdateRimShell(int index, Renderer ball, float heat)
        {
            if (index < 0 || index >= rimShells.Count) return;
            var shell = rimShells[index];
            if (shell == null || ball == null) return;

            if (heat <= 0.02f)
            {
                shell.gameObject.SetActive(false);
                return;
            }

            // PIT-02: while paused (live game), freeze shell pose/visibility — no animate.
            if (lastPaused && !verifyForcedActive)
                return;

            shell.gameObject.SetActive(true);
            var bt = ball.transform;
            shell.position = bt.position;
            shell.rotation = bt.rotation;
            // Slightly larger than visual ball; mesh is unit diameter so lossyScale ≈ diameter.
            float d = Mathf.Max(bt.lossyScale.x, Mathf.Max(bt.lossyScale.y, bt.lossyScale.z));
            if (d < 0.05f) d = VisualDiameter;
            float shellD = d * (1.035f + 0.015f * heat);
            shell.localScale = Vector3.one * shellD;

            var mr = shell.GetComponent<MeshRenderer>();
            if (mr != null && rimShellMat != null)
            {
                var mpb = Block;
                mpb.Clear();
                Color c = RimShellColor;
                c.a = Mathf.Clamp01(0.16f + 0.38f * heat);
                mpb.SetColor(IdColor, c);
                mpb.SetColor(IdEmission, HotEmission * (0.35f + 0.55f * heat));
                mr.SetPropertyBlock(mpb);
            }
        }

        private void ClearLooks(bool destroyShells)
        {
            for (int i = 0; i < boundBalls.Count; i++)
            {
                var r = boundBalls[i];
                if (r != null)
                    r.SetPropertyBlock(null);
            }

            for (int i = 0; i < rimShells.Count; i++)
            {
                var shell = rimShells[i];
                if (shell == null) continue;
                if (destroyShells)
                {
                    if (Application.isPlaying) Destroy(shell.gameObject);
                    else DestroyImmediate(shell.gameObject);
                }
                else shell.gameObject.SetActive(false);
            }
            if (destroyShells)
                rimShells.Clear();
        }

        private void ArmEmissionKeywordOnce()
        {
            if (emissionKeywordArmed) return;
            var mat = BasketballFactory.SharedMaterial;
            if (mat == null) return;
            // Runtime-only keyword so MPB _EmissionColor is visible; do not serialize the .mat asset.
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", Color.black);
            emissionKeywordArmed = true;
        }
    }
}
