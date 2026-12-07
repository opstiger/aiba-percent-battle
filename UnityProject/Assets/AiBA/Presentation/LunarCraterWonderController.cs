using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-09 · Exclusive lunarCrater wonders port of Web
    /// <c>src/rendering/lunar-hare.js</c> + lunar sections of
    /// <c>src/rendering/world-wonders.js</c> (frozen 71d3509 / v2.49.16).
    ///
    /// Fills missing wonders only (PIT-04):
    /// - Hopping jade hare (~0.68 m procedural proxy; Web uses jade-rabbit.glb)
    /// - GRK-30: oval body + tapered ear blades (still procedural; not GLB)
    /// - 1/6G regolith dust bursts (footstep / ball landing) + ambient electrostatic dust
    /// - High-altitude blue earthrise billboard (LunarEarth shader) with slow rotation cue
    /// - High-streak starfield aurora curtains (exclusive LunarStreakAurora)
    /// Eclipse deepening is owned by <see cref="ProgressiveVenuesEvolutionController"/> —
    /// this controller only reads <c>EclipseAmount</c> to tint hare halo / earth strength.
    ///
    /// Auto-mounts when ActiveVenue is LunarCrater (Theater90sVolumetricRig pattern).
    /// Does not edit dirty RackRushSession / TrainingGymRackRushDriver / VenuePresetManager /
    /// AiBAFilmicGrade / ProgressiveVenuesEvolutionController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LunarCraterWonderController : MonoBehaviour
    {
        private enum HareState
        {
            Hidden = 0,
            Invited,
            Arrive,
            Listen,
            Bound,
            Leave,
            Afterglow,
            Gone
        }

        private VenuePresetManager manager;
        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private ProgressiveVenuesEvolutionController progressive;
        private bool noticeSubscribed;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceRebuild;
        private bool built;
        private bool forceActive;
        private bool lastPaused;

        private GameObject root;
        private GameObject hareRoot;
        private Transform hareBody;
        private Transform hareHead;
        private Transform hareEarL;
        private Transform hareEarR;
        private Transform hareForeL;
        private Transform hareForeR;
        private Transform hareHindL;
        private Transform hareHindR;
        private Transform hareTail;
        private Transform hareHalo;
        private Material hareCoatMat;
        private Material hareHaloMat;
        private bool hasGrk30HareSilhouette;
        private Material earthMat;
        private MeshRenderer earthRenderer;
        private ParticleSystem ambientDust;
        private ParticleSystem burstDust;
        private readonly List<MeshRenderer> auroraRenderers = new List<MeshRenderer>(4);
        private readonly List<Material> auroraMats = new List<Material>(4);
        private readonly List<Material> runtimeMats = new List<Material>(16);
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>(8);
        private readonly List<Texture2D> runtimeTextures = new List<Texture2D>(4);

        private HareState hareState = HareState.Hidden;
        private float hareAge;
        private float hareStateT;
        private float hareDuration = 2f;
        private float hareX = -3.6f;
        private float hareZ = -12.7f;
        private float hareY0;
        private float hareYaw = 0.55f;
        private float hareGaze;
        private float hareFlank = 1f;
        private float hareFromX, hareFromZ, hareToX, hareToZ, hareTakeoffYaw;
        private int hareHops;
        private float hareEarBeat;
        private float hareCurious;
        private float hareLift;
        private float hareCompress;
        private float hareFlight;
        private float hareScale = 1f;
        private float earFlick;
        private int makesForHare;
        private float missionClock = -1f;
        private bool hareVisitArmed = true;

        private int streak;
        private float auroraStrength;
        private float earthSpin;
        private float eclipseRead;
        private float clock;

        public bool IsBuilt => built;
        public bool IsActiveForLunar => built && root != null && root.activeSelf;
        public bool HasHare => hareRoot != null;
        public bool HasGrk30HareSilhouette => hasGrk30HareSilhouette && hareRoot != null;
        public bool HasEarthrise => earthRenderer != null;
        public bool HasAmbientDust => ambientDust != null;
        public bool HasBurstDust => burstDust != null;
        public int AuroraCurtainCount => auroraRenderers.Count;
        public float AuroraStrength => auroraStrength;
        public float EclipseRead => eclipseRead;
        public int CurrentStreak => streak;
        public int HareHops => hareHops;
        public string HareStateName => hareState.ToString();
        public bool IsNoticeSubscribed => noticeSubscribed;
        public bool IsPaused => lastPaused;
        public Vector3 HareWorldPosition =>
            hareRoot != null ? hareRoot.transform.position : new Vector3(hareX, hareY0, hareZ);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<LunarCraterWonderController>() != null) return;
            var host = new GameObject("LunarCraterWonderController");
            DontDestroyOnLoad(host);
            host.AddComponent<LunarCraterWonderController>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveRefs();
            TrySubscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            ResolveRefs();
            TrySubscribe();

            VenuePresetKind active = forceActive
                ? VenuePresetKind.LunarCrater
                : (manager != null ? manager.ActiveVenue : lastVenue);
            bool wantLunar = active == VenuePresetKind.LunarCrater;

            if (forceRebuild || active != lastVenue)
            {
                lastVenue = active;
                forceRebuild = false;
                if (wantLunar) EnsureBuiltAndShow();
                else Hide();
            }

            if (!wantLunar || !built) return;

            SyncPause();
            if (lastPaused) return;

            float dt = Time.deltaTime;
            clock += dt;
            ReadEclipse();
            ReadStreak();
            StepHare(dt);
            StepAurora(dt);
            StepEarth(dt);
            SyncEclipseTints();
        }

        /// <summary>Verifier / debug: force lunar wonders regardless of VenuePresetManager.</summary>
        public void ForceActivateForVerify(Transform parent = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.LunarCrater;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
            InviteHareNow();
            SetStreak(5);
            auroraStrength = 0.92f; // snap for verify stills (runtime still eases via StepAurora)
            StepAurora(0f);
            TriggerDustBurst(new Vector3(hareX, 0.05f, hareZ), 1.0f);
            for (int i = 0; i < 12; i++) StepTime(0.05f);
        }

        public void RequestRebuild()
        {
            forceRebuild = true;
            TeardownVisuals();
            built = false;
        }

        /// <summary>GRK-22 verifier: clear force-active and hide with particle Stop/Clear.</summary>
        public void ForceDeactivateForVerify()
        {
            forceActive = false;
            Hide();
        }

        public GameObject FxRoot => root;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(root);

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            GateParticles(ambientDust, !paused);
            GateParticles(burstDust, !paused);
        }

        public void SetStreak(int value)
        {
            streak = Mathf.Max(0, value);
        }

        public void InviteHareNow()
        {
            if (!built) return;
            if (hareState == HareState.Hidden || hareState == HareState.Gone || hareState == HareState.Afterglow)
                BeginArrive();
        }

        public void TriggerDustBurst(Vector3 worldPos, float impulse01 = 1f)
        {
            if (burstDust == null) return;
            float amp = Mathf.Clamp01(impulse01);
            var emit = new ParticleSystem.EmitParams();
            emit.position = worldPos + Vector3.up * 0.04f;
            // 1/6G loft — slow rise then settle
            int count = Mathf.RoundToInt(28 + amp * 64);
            for (int i = 0; i < count; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                float rad = Random.Range(0.05f, 0.55f + amp * 0.55f);
                emit.position = worldPos + new Vector3(Mathf.Cos(ang) * rad, Random.Range(0.02f, 0.12f), Mathf.Sin(ang) * rad);
                emit.velocity = new Vector3(
                    Mathf.Cos(ang) * Random.Range(0.15f, 0.85f + amp),
                    Random.Range(0.55f, 1.65f + amp) * 0.55f, // low-G loft
                    Mathf.Sin(ang) * Random.Range(0.15f, 0.85f + amp));
                // PIT-01: Particle.startColor is Color32
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.35f + amp * 0.45f) * 255f);
                emit.startColor = new Color32(216, 204, 184, a);
                emit.startSize = Random.Range(0.08f, 0.28f + amp * 0.16f);
                emit.startLifetime = Random.Range(0.9f, 2.4f);
                burstDust.Emit(emit, 1);
            }
        }

        public void StepTime(float dt)
        {
            if (!built || lastPaused) return;
            ResolveRefs(); // pick up GRK-03 ProgressiveVenuesEvolutionController if attached later
            clock += dt;
            ReadEclipse();
            StepHare(dt);
            StepAurora(dt);
            StepEarth(dt);
            SyncEclipseTints();
            if (ambientDust != null) ambientDust.Simulate(dt, true, false, true);
            if (burstDust != null) burstDust.Simulate(dt, true, false, true);
        }

        public void ResetOnSwitch()
        {
            streak = 0;
            auroraStrength = 0f;
            makesForHare = 0;
            missionClock = -1f;
            hareVisitArmed = Random.value < 0.32f;
            hareState = HareState.Hidden;
            if (hareRoot != null) hareRoot.SetActive(false);
            foreach (var mr in auroraRenderers)
                if (mr != null) mr.enabled = false;
        }

        private void EnsureBuiltAndShow(Transform parent = null)
        {
            if (!built) BuildVisuals(parent);
            else if (parent != null && root != null && root.transform.parent != parent)
                root.transform.SetParent(parent, true);
            if (root != null) root.SetActive(true);
        }

        private void Hide()
        {
            // GRK-22: deactivate + Stop/Clear residual particles / lights
            GrkVenueFxLifecycle.HideRoot(root);
            forceActive = false;
        }

        private void ResolveRefs()
        {
            if (manager == null) manager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (progressive == null) progressive = FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
        }

        private void SyncPause()
        {
            // PIT-02
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) SetPaused(paused);
        }

        private void ReadEclipse()
        {
            if (progressive != null && progressive.isActiveAndEnabled)
                eclipseRead = progressive.EclipseAmount;
        }

        private void ReadStreak()
        {
            if (liveDriver != null && liveDriver.HotHand != null)
                streak = liveDriver.HotHand.CurrentStreak;
            else if (liveDriver != null && liveDriver.Session != null)
                streak = liveDriver.Session.CurrentStreak;
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            root = new GameObject("GRK09_LunarCraterWonderRoot");
            if (parent != null) root.transform.SetParent(parent, false);
            else DontDestroyOnLoad(root);

            BuildEarthrise();
            BuildAmbientDust();
            BuildBurstDust();
            BuildJadeHare();
            BuildAuroraCurtains();

            built = true;
            hareVisitArmed = true;
            Debug.Log(
                $"[GRK-09] lunar wonders built: hare={(HasHare ? 1 : 0)} earth={(HasEarthrise ? 1 : 0)} " +
                $"ambient={(HasAmbientDust ? 1 : 0)} burst={(HasBurstDust ? 1 : 0)} aurora={AuroraCurtainCount}");
        }

        private void BuildEarthrise()
        {
            // Prefer exclusive billboard using existing LunarEarth shader (VenuePresetManager
            // fallback also places LunarEarthrise; APlus early-return skips it — we fill that gap).
            Shader earthShader = Resources.Load<Shader>("AiBA/Shaders/LunarEarth")
                                 ?? Shader.Find("AiBA/LunarEarth");
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "GRK09_LunarEarthrise";
            go.transform.SetParent(root.transform, false);
            // world-wonders.js earth at (16.5, 18.5, -76); Unity LH → negate X for visual parity with VPM fallback.
            go.transform.position = new Vector3(-16.5f, 18.5f, -76f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = new Vector3(25f, 25f, 1f);
            DestroyCollider(go);
            earthMat = earthShader != null
                ? new Material(earthShader) { hideFlags = HideFlags.HideAndDontSave }
                : new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = new Color(0.22f, 0.45f, 0.78f, 0.95f)
                };
            if (earthMat.HasProperty("_SunDir"))
                earthMat.SetVector("_SunDir", new Vector4(-0.88f, 0.31f, -0.17f, 0f));
            runtimeMats.Add(earthMat);
            earthRenderer = go.GetComponent<MeshRenderer>();
            earthRenderer.sharedMaterial = earthMat;
            earthRenderer.shadowCastingMode = ShadowCastingMode.Off;
            earthRenderer.receiveShadows = false;
        }

        private void BuildAmbientDust()
        {
            var go = new GameObject("GRK09_LunarElectrostaticDust");
            go.transform.SetParent(root.transform, false);
            ambientDust = go.AddComponent<ParticleSystem>();
            var main = ambientDust.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 8f;
            main.startSize = 0.035f;
            main.startSpeed = 0.05f;
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.02f; // near-zero electrostatic float
            // PIT-01 path: use Color (Unity converts); avoid raw float→Color32 mistakes
            main.startColor = new Color(0.78f, 0.76f, 0.70f, 0.35f);
            var emission = ambientDust.emission;
            emission.rateOverTime = 14f;
            var shape = ambientDust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 3.5f, 28f);
            go.transform.position = new Vector3(0f, 1.2f, -6f);
            var col = ambientDust.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.85f, 0.82f, 0.74f), 0f), new GradientColorKey(new Color(0.65f, 0.62f, 0.58f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewParticleMat(new Color(0.85f, 0.80f, 0.72f, 0.5f));
            ambientDust.Play(true);
        }

        private void BuildBurstDust()
        {
            var go = new GameObject("GRK09_LunarDustBurst");
            go.transform.SetParent(root.transform, false);
            burstDust = go.AddComponent<ParticleSystem>();
            var main = burstDust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 1.6f;
            main.startSize = 0.08f;
            main.startSpeed = 0.4f;
            main.maxParticles = 256;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.166f; // 1/6G
            main.startColor = new Color(0.85f, 0.80f, 0.72f, 0.55f);
            var emission = burstDust.emission;
            emission.rateOverTime = 0f;
            var shape = burstDust.shape;
            shape.enabled = false;
            var col = burstDust.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.90f, 0.86f, 0.78f), 0f), new GradientColorKey(new Color(0.55f, 0.52f, 0.48f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sol = burstDust.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewParticleMat(new Color(0.88f, 0.82f, 0.72f, 0.65f));
        }

        private void BuildJadeHare()
        {
            // Procedural ~0.68 m spirit-hare proxy (Web loads assets/lunar/jade-rabbit.glb).
            // GRK-30: oval body + tapered ear blades replace capsule stack silhouette.
            hasGrk30HareSilhouette = false;
            hareRoot = new GameObject("GRK09_LunarJadeRabbit");
            hareRoot.transform.SetParent(root.transform, false);
            hareY0 = 0f;
            hareRoot.transform.position = new Vector3(hareX, hareY0, hareZ);
            hareRoot.SetActive(false);

            hareCoatMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.72f, 0.92f, 0.90f, 1f)
            };
            if (hareCoatMat.HasProperty("_BaseColor")) hareCoatMat.SetColor("_BaseColor", new Color(0.72f, 0.92f, 0.90f, 1f));
            if (hareCoatMat.HasProperty("_Metallic")) hareCoatMat.SetFloat("_Metallic", 0.18f);
            if (hareCoatMat.HasProperty("_Glossiness")) hareCoatMat.SetFloat("_Glossiness", 0.48f);
            if (hareCoatMat.HasProperty("_Smoothness")) hareCoatMat.SetFloat("_Smoothness", 0.48f);
            if (hareCoatMat.HasProperty("_EmissionColor"))
            {
                hareCoatMat.EnableKeyword("_EMISSION");
                hareCoatMat.SetColor("_EmissionColor", new Color(0.12f, 0.45f, 0.48f) * 0.55f);
            }
            runtimeMats.Add(hareCoatMat);

            Mesh oval = Grk30ProceduralSilhouette.OvalBody(0.5f, 0.5f, 0.5f, 14, 10, runtimeMeshes);
            Mesh ear = Grk30ProceduralSilhouette.TaperedEar(0.22f, 0.07f, 0.02f, 0.035f, 6, runtimeMeshes);

            hareBody = MakeHareMeshPart(hareRoot.transform, "HareBody_GRK30", oval,
                new Vector3(0f, 0.28f, 0f), new Vector3(0.24f, 0.18f, 0.34f), Quaternion.Euler(12f, 0f, 0f));
            MakeHareMeshPart(hareBody, "HareChest_GRK30", oval,
                new Vector3(0f, 0.02f, 0.08f), new Vector3(0.18f, 0.14f, 0.16f), Quaternion.identity);
            hareHead = MakeHareMeshPart(hareBody, "HareHead_GRK30", oval,
                new Vector3(0f, 0.12f, 0.22f), new Vector3(0.16f, 0.15f, 0.18f), Quaternion.identity);
            MakeHareMeshPart(hareHead, "HareSnout_GRK30", oval,
                new Vector3(0f, -0.01f, 0.09f), new Vector3(0.08f, 0.06f, 0.10f), Quaternion.identity);

            hareEarL = MakeHareMeshPart(hareHead, "HareEarL_GRK30", ear,
                new Vector3(-0.05f, 0.06f, -0.02f), new Vector3(1f, 1f, 1f), Quaternion.Euler(8f, -8f, -18f));
            hareEarR = MakeHareMeshPart(hareHead, "HareEarR_GRK30", ear,
                new Vector3(0.05f, 0.06f, -0.02f), new Vector3(1f, 1f, 1f), Quaternion.Euler(8f, 8f, 18f));

            hareForeL = MakeHarePart(hareBody, "HareForeL", PrimitiveType.Capsule,
                new Vector3(-0.07f, -0.12f, 0.12f), new Vector3(0.04f, 0.09f, 0.04f), Quaternion.identity);
            hareForeR = MakeHarePart(hareBody, "HareForeR", PrimitiveType.Capsule,
                new Vector3(0.07f, -0.12f, 0.12f), new Vector3(0.04f, 0.09f, 0.04f), Quaternion.identity);
            hareHindL = MakeHarePart(hareBody, "HareHindL", PrimitiveType.Capsule,
                new Vector3(-0.08f, -0.10f, -0.14f), new Vector3(0.05f, 0.11f, 0.05f), Quaternion.identity);
            hareHindR = MakeHarePart(hareBody, "HareHindR", PrimitiveType.Capsule,
                new Vector3(0.08f, -0.10f, -0.14f), new Vector3(0.05f, 0.11f, 0.05f), Quaternion.identity);
            hareTail = MakeHareMeshPart(hareBody, "HareTail_GRK30", oval,
                new Vector3(0f, 0.02f, -0.22f), new Vector3(0.09f, 0.09f, 0.09f), Quaternion.identity);

            // Amber iris dots
            MakeHarePart(hareHead, "HareEyeL", PrimitiveType.Sphere,
                new Vector3(-0.055f, 0.02f, 0.07f), new Vector3(0.035f, 0.035f, 0.035f), Quaternion.identity,
                new Color(0.95f, 0.72f, 0.18f));
            MakeHarePart(hareHead, "HareEyeR", PrimitiveType.Sphere,
                new Vector3(0.055f, 0.02f, 0.07f), new Vector3(0.035f, 0.035f, 0.035f), Quaternion.identity,
                new Color(0.95f, 0.72f, 0.18f));

            // Encounter halo (additive)
            var haloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haloGo.name = "HareHalo";
            DestroyCollider(haloGo);
            hareHalo = haloGo.transform;
            hareHalo.SetParent(hareBody, false);
            hareHalo.localPosition = new Vector3(0f, 0.08f, 0f);
            hareHalo.localScale = new Vector3(1.1f, 1.1f, 1f);

            hareHaloMat = NewGlowMat(new Color(0.35f, 0.90f, 1.0f, 0.42f));
            runtimeMats.Add(hareHaloMat);
            var hmr = haloGo.GetComponent<MeshRenderer>();
            hmr.sharedMaterial = hareHaloMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;

            // Overall scale ~0.68 m spirit height
            hareRoot.transform.localScale = Vector3.one * 1.15f;
            hasGrk30HareSilhouette = hareBody != null && hareEarL != null && hareEarR != null;
        }

        private Transform MakeHareMeshPart(Transform parent, string name, Mesh mesh,
            Vector3 localPos, Vector3 localScale, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = localRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = hareCoatMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        private Transform MakeHarePart(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Quaternion localRot, Color? overrideColor = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyCollider(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (overrideColor.HasValue)
            {
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = overrideColor.Value
                };
                runtimeMats.Add(mat);
                mr.sharedMaterial = mat;
            }
            else mr.sharedMaterial = hareCoatMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        private void BuildAuroraCurtains()
        {
            Shader auroraShader = Resources.Load<Shader>("AiBA/Shaders/LunarStreakAurora")
                                  ?? Shader.Find("AiBA/LunarStreakAurora")
                                  ?? Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                                  ?? Shader.Find("AiBA/AdditiveGlow");
            var specs = new (Vector3 pos, Vector3 scale, Color tint, float phase)[]
            {
                (new Vector3(-7f, 22f, -61f), new Vector3(40f, 12f, 1f), new Color(0.39f, 0.85f, 0.63f, 1f), 0f),
                (new Vector3(12f, 31f, -73f), new Vector3(46f, 14f, 1f), new Color(0.34f, 0.54f, 0.63f, 1f), 2.3f),
            };
            for (int i = 0; i < specs.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"GRK09_AuroraCurtain_{i}";
                DestroyCollider(go);
                go.transform.SetParent(root.transform, false);
                go.transform.position = specs[i].pos;
                go.transform.localScale = specs[i].scale;
                go.transform.rotation = Quaternion.Euler(8f, 18f * (i == 0 ? -1f : 1f), 0f);
                Material mat;
                if (auroraShader != null && auroraShader.name.Contains("LunarStreakAurora"))
                {
                    mat = new Material(auroraShader) { hideFlags = HideFlags.HideAndDontSave };
                    mat.SetColor("_Tint", specs[i].tint);
                    mat.SetFloat("_Phase", specs[i].phase);
                    mat.SetFloat("_Strength", 0f);
                }
                else
                {
                    mat = NewGlowMat(new Color(specs[i].tint.r, specs[i].tint.g, specs[i].tint.b, 0f));
                }
                runtimeMats.Add(mat);
                auroraMats.Add(mat);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
                auroraRenderers.Add(mr);
            }
        }

        private void BeginArrive()
        {
            hareState = HareState.Arrive;
            hareStateT = 0f;
            hareAge = 0f;
            hareHops = 0;
            hareCurious = 0f;
            hareEarBeat = 0.25f + Random.value * 0.6f;
            hareFlank = Random.value < 0.5f ? -1f : 1f;
            float bank = Random.value < 0.5f ? -1f : 1f;
            hareX = bank * (3.1f + Random.value * 0.65f);
            hareZ = -10.4f - Random.value * 0.65f;
            hareY0 = 0f;
            hareYaw = Mathf.Atan2(-hareX, TrainingGymConfig.HoopCenter.z - hareZ) + hareFlank * 0.85f;
            hareScale = 0f;
            if (hareRoot != null)
            {
                hareRoot.SetActive(true);
                hareRoot.transform.position = new Vector3(hareX, hareY0, hareZ);
                hareRoot.transform.rotation = Quaternion.Euler(0f, hareYaw * Mathf.Rad2Deg, 0f);
            }
            TriggerDustBurst(new Vector3(hareX, 0.05f, hareZ), 0.55f);
        }

        private void StepHare(float dt)
        {
            if (hareRoot == null) return;

            // Invite after a few makes (Web: hareVisit && makes>=3 && missionTime>=15)
            if (missionClock >= 0f) missionClock += dt;
            if (hareVisitArmed && makesForHare >= 3 && missionClock >= 8f
                && (hareState == HareState.Hidden || hareState == HareState.Gone))
            {
                BeginArrive();
            }

            if (hareState == HareState.Hidden || hareState == HareState.Gone)
            {
                if (hareRoot.activeSelf) hareRoot.SetActive(false);
                return;
            }

            hareStateT += dt;
            hareAge += dt;
            hareCurious = Mathf.Max(0f, hareCurious - dt);

            float look = 0f;
            hareLift = 0f;
            hareCompress = 0f;
            hareFlight = 0f;
            float stretch = 0f;

            if (hareState == HareState.Arrive)
            {
                hareScale = Smoothstep(hareStateT, 0f, 0.86f);
                if (hareStateT >= 0.86f)
                {
                    hareState = HareState.Listen;
                    hareStateT = 0f;
                    hareDuration = 1.5f + Random.value * 3.1f;
                    hareEarBeat = 0.25f + Random.value * 0.6f;
                }
            }
            else if (hareState == HareState.Listen)
            {
                hareScale = 1f;
                look = Mathf.Sin(Mathf.PI * Mathf.Min(1f, hareStateT / Mathf.Max(0.01f, hareDuration))) * 0.42f;
                Vector3 focus = TrainingGymConfig.HoopCenter;
                if (liveDriver != null && liveDriver.Session != null)
                {
                    var o = liveDriver.Session.CurrentShooterOrigin;
                    focus = new Vector3((float)o.x, 0f, (float)o.z); // PIT-03
                }
                float bearing = Mathf.Atan2(focus.x - hareX, focus.z - hareZ);
                float delta = Mathf.Atan2(Mathf.Sin(bearing - hareYaw), Mathf.Cos(bearing - hareYaw));
                hareGaze += (Mathf.Clamp(delta, -0.72f, 0.72f) - hareGaze) * Mathf.Min(1f, dt * 7f);
                hareYaw += (delta + hareFlank * 0.68f) * Mathf.Min(1f, dt * 2f);
                if (hareStateT > hareDuration && hareCurious <= 0f)
                {
                    hareStateT = 0f;
                    if (hareAge > 12f || hareHops >= 3)
                    {
                        hareState = HareState.Leave;
                        TriggerDustBurst(new Vector3(hareX, 0.05f, hareZ), 0.7f);
                    }
                    else
                    {
                        hareState = HareState.Bound;
                        hareHops++;
                        hareDuration = 0.64f + Random.value * 0.24f;
                        hareFromX = hareX;
                        hareFromZ = hareZ;
                        float reach = 0.85f + Random.value * 1.45f;
                        if (Mathf.Abs(hareX + hareFlank * reach) > 5.8f || Mathf.Abs(hareX + hareFlank * reach) < 2.2f)
                            hareFlank *= -1f;
                        hareToX = hareX + hareFlank * reach;
                        hareToZ = Mathf.Clamp(hareZ + (Random.value - 0.4f) * 1.6f, -11.45f, -10.05f);
                        hareTakeoffYaw = Mathf.Atan2(hareToX - hareX, hareToZ - hareZ);
                    }
                }
            }
            else if (hareState == HareState.Bound)
            {
                hareScale = 1f;
                float u = Mathf.Min(1f, hareStateT / Mathf.Max(0.01f, hareDuration));
                hareFlight = Mathf.Clamp01((u - 0.22f) / 0.64f);
                hareCompress = Mathf.Sin(Mathf.PI * Mathf.Min(1f, u / 0.22f)) * 0.10f
                               + Mathf.Sin(Mathf.PI * Mathf.Max(0f, (u - 0.86f) / 0.14f)) * 0.072f;
                hareLift = 4f * hareFlight * (1f - hareFlight) * (0.42f + 0.09f * hareHops);
                stretch = hareLift * 0.10f - hareCompress;
                hareX = Mathf.Lerp(hareFromX, hareToX, hareFlight);
                hareZ = Mathf.Lerp(hareFromZ, hareToZ, hareFlight);
                float yawDelta = Mathf.Atan2(Mathf.Sin(hareTakeoffYaw - hareYaw), Mathf.Cos(hareTakeoffYaw - hareYaw));
                hareYaw += yawDelta * Mathf.Min(1f, dt * 12f);
                if (u >= 1f)
                {
                    TriggerDustBurst(new Vector3(hareX, 0.05f, hareZ), 0.45f); // footstep dust
                    if (Random.value < 0.42f) hareFlank *= -1f;
                    hareState = HareState.Listen;
                    hareStateT = 0f;
                    hareDuration = 1.5f + Random.value * 3.1f;
                }
            }
            else if (hareState == HareState.Leave)
            {
                float exit = Mathf.Clamp01(hareStateT / 0.7f);
                hareScale = 1f - Smoothstep(exit, 0.25f, 1f);
                hareLift = Mathf.Sin(exit * Mathf.PI) * 0.62f;
                hareX += Mathf.Sin(hareYaw) * dt * 2.1f;
                hareZ += Mathf.Cos(hareYaw) * dt * 2.1f;
                if (hareStateT >= 0.7f)
                {
                    hareRoot.SetActive(false);
                    hareState = HareState.Afterglow;
                    hareStateT = 0f;
                }
            }
            else if (hareState == HareState.Afterglow)
            {
                if (hareStateT > 2.4f) hareState = HareState.Gone;
                return;
            }

            if (!hareRoot.activeSelf && hareState != HareState.Leave && hareState != HareState.Afterglow && hareState != HareState.Gone)
                hareRoot.SetActive(true);

            float breath = hareState == HareState.Listen ? 0.012f * Mathf.Sin(hareAge * 3.4f) : 0f;
            hareRoot.transform.position = new Vector3(hareX, hareY0 + hareLift - hareCompress * 0.2f, hareZ);
            hareRoot.transform.rotation = Quaternion.Euler(0f, hareYaw * Mathf.Rad2Deg, 0f);
            hareRoot.transform.localScale = Vector3.one * (1.15f * Mathf.Max(0.001f, hareScale));

            if (hareBody != null)
            {
                hareBody.localScale = new Vector3(1f - stretch * 0.4f, 1f + stretch + breath, 1f - stretch * 0.4f);
                hareBody.localRotation = Quaternion.Euler(
                    (hareState == HareState.Bound ? -0.21f * Mathf.Sin(hareFlight * Mathf.PI * 2f) : -0.025f * look) * Mathf.Rad2Deg,
                    0f, 0f);
            }
            if (hareState != HareState.Listen) hareGaze *= Mathf.Exp(-dt * 6f);
            if (hareHead != null)
            {
                hareHead.localRotation = Quaternion.Euler(
                    (-look * 0.16f - hareCurious * 0.12f + hareCompress) * Mathf.Rad2Deg,
                    (hareGaze + look * 0.11f) * Mathf.Rad2Deg,
                    (hareFlank * look * 0.14f) * Mathf.Rad2Deg);
            }
            earFlick = hareState == HareState.Listen
                ? Mathf.Exp(-Mathf.Pow((hareStateT - hareEarBeat) * 9f, 2f))
                : 0f;
            if (hareEarL != null)
                hareEarL.localRotation = Quaternion.Euler((-0.09f - hareLift * 0.75f) * Mathf.Rad2Deg, look * 0.25f * Mathf.Rad2Deg, (0.16f + earFlick * 0.36f) * Mathf.Rad2Deg);
            if (hareEarR != null)
                hareEarR.localRotation = Quaternion.Euler((-0.40f - hareLift * 0.52f + hareCurious * 0.16f) * Mathf.Rad2Deg, -look * 0.34f * Mathf.Rad2Deg, (-0.39f - look * 0.20f) * Mathf.Rad2Deg);
            if (hareForeL != null) hareForeL.localRotation = Quaternion.Euler((-hareLift * (1.04f + 0.56f * hareFlight)) * Mathf.Rad2Deg, 0f, 0f);
            if (hareForeR != null) hareForeR.localRotation = Quaternion.Euler((-hareLift * (0.75f + 0.48f * hareFlight)) * Mathf.Rad2Deg, 0f, 0f);
            if (hareHindL != null) hareHindL.localRotation = Quaternion.Euler((hareLift * (1.95f - 3.15f * hareFlight)) * Mathf.Rad2Deg, 0f, 0f);
            if (hareHindR != null) hareHindR.localRotation = Quaternion.Euler((hareLift * (1.62f - 2.9f * hareFlight)) * Mathf.Rad2Deg, 0f, 0f);
            if (hareTail != null) hareTail.localRotation = Quaternion.Euler((hareLift * 0.25f) * Mathf.Rad2Deg, 0f, 0f);

            if (hareHalo != null)
            {
                // Billboard toward main camera
                var cam = Camera.main;
                if (cam != null) hareHalo.rotation = Quaternion.LookRotation(hareHalo.position - cam.transform.position, Vector3.up);
                float glow = hareScale * (0.31f + 0.15f * eclipseRead);
                if (hareHaloMat != null && hareHaloMat.HasProperty("_Color"))
                {
                    var c = hareHaloMat.color;
                    c.a = glow * 0.72f;
                    hareHaloMat.color = c;
                }
            }
        }

        private void StepAurora(float dt)
        {
            float target = streak >= 8 ? 1.15f : streak >= 5 ? 0.92f : streak >= 3 ? 0.62f : 0f;
            auroraStrength = Mathf.MoveTowards(auroraStrength, target, dt * (target > auroraStrength ? 1.8f : 0.55f));
            bool show = auroraStrength > 0.02f;
            for (int i = 0; i < auroraRenderers.Count; i++)
            {
                var mr = auroraRenderers[i];
                if (mr == null) continue;
                mr.enabled = show;
                var mat = i < auroraMats.Count ? auroraMats[i] : null;
                if (mat == null) continue;
                if (mat.HasProperty("_Strength")) mat.SetFloat("_Strength", auroraStrength);
                if (mat.HasProperty("_Color"))
                {
                    var c = mat.color;
                    c.a = Mathf.Clamp01(auroraStrength * 0.55f);
                    mat.color = c;
                }
            }
        }

        private void StepEarth(float dt)
        {
            if (earthRenderer == null) return;
            earthSpin += dt * 0.003f * Mathf.Rad2Deg * 60f; // slow visual cue; shader also spins via _Time
            // Keep facing camera-ish billboard while allowing a tiny roll for "rotation" read in stills.
            earthRenderer.transform.rotation = Quaternion.Euler(0f, 180f, earthSpin * 0.15f);
            // Nudge position slightly with eclipse (compose with GRK-03, do not fight its EarthProxy sphere)
            float ey = Mathf.Lerp(18.5f, 19.2f, eclipseRead);
            var p = earthRenderer.transform.position;
            earthRenderer.transform.position = new Vector3(p.x, ey, p.z);
        }

        private void SyncEclipseTints()
        {
            if (hareHaloMat != null && hareHaloMat.HasProperty("_Color"))
            {
                Color baseCol = Color.Lerp(new Color(0.35f, 0.90f, 1f), new Color(1f, 0.45f, 0.18f), eclipseRead);
                baseCol.a = hareHaloMat.color.a;
                hareHaloMat.color = baseCol;
            }
        }

        private void TrySubscribe()
        {
            if (liveDriver == null) return;
            if (liveDriver.Session == null) return;
            if (noticeSubscribed && subscribedSession == liveDriver.Session) return;
            Unsubscribe();
            subscribedSession = liveDriver.Session;
            subscribedSession.NoticePublished += HandleNotice;
            noticeSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (noticeSubscribed && subscribedSession != null)
                subscribedSession.NoticePublished -= HandleNotice;
            noticeSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (lastVenue != VenuePresetKind.LunarCrater && !forceActive) return;

            if (notice.kind == RackRushEvent.ShotResolved)
            {
                if (missionClock < 0f) missionClock = 0f;
                Vector3 land = TrainingGymConfig.HoopCenter;
                land.y = 0.08f;
                if (liveDriver != null && liveDriver.Session != null)
                {
                    var origin = liveDriver.Session.CurrentShooterOrigin;
                    // Dust near hoop on make, near shooter feet on miss/landing feel (PIT-03)
                    land = notice.made
                        ? new Vector3(TrainingGymConfig.HoopCenter.x, 0.08f, TrainingGymConfig.HoopCenter.z)
                        : new Vector3((float)origin.x, 0.08f, (float)origin.z);
                }
                TriggerDustBurst(land, notice.made ? 0.85f : 0.55f);

                if (notice.made)
                {
                    makesForHare++;
                    if (hareState == HareState.Listen) hareCurious = 1.25f;
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ResetOnSwitch();
            }
            else if (notice.kind == RackRushEvent.BallReleased)
            {
                if (missionClock < 0f) missionClock = 0f;
            }
        }

        private static void GateParticles(ParticleSystem ps, bool on)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.enabled = on;
            if (!on) ps.Pause(true);
            else if (!ps.isPlaying) ps.Play(true);
        }

        private Material NewParticleMat(Color tint)
        {
            Shader sh = Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Particles/Additive")
                        ?? Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("AiBA/AdditiveGlow")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_Color")) mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            runtimeMats.Add(mat);
            return mat;
        }

        private Material NewGlowMat(Color tint)
        {
            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("AiBA/AdditiveGlow")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_Color")) mat.color = tint;
            runtimeMats.Add(mat);
            return mat;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
        }

        private static float Smoothstep(float x, float edge0, float edge1)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private void TeardownVisuals()
        {
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
                root = null;
            }
            ambientDust = null;
            burstDust = null;
            earthRenderer = null;
            earthMat = null;
            hareRoot = null;
            hareBody = hareHead = hareEarL = hareEarR = null;
            hareForeL = hareForeR = hareHindL = hareHindR = hareTail = hareHalo = null;
            hareCoatMat = hareHaloMat = null;
            auroraRenderers.Clear();
            auroraMats.Clear();
            foreach (var m in runtimeMats)
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            runtimeMats.Clear();
            foreach (var mesh in runtimeMeshes)
                if (mesh != null)
                {
                    if (Application.isPlaying) Object.Destroy(mesh);
                    else Object.DestroyImmediate(mesh);
                }
            runtimeMeshes.Clear();
            foreach (var tex in runtimeTextures)
                if (tex != null)
                {
                    if (Application.isPlaying) Object.Destroy(tex);
                    else Object.DestroyImmediate(tex);
                }
            runtimeTextures.Clear();
            built = false;
        }
    }
}
