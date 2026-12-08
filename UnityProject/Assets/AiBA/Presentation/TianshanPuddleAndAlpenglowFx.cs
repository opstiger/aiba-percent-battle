using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-12 / GRK-21 · Exclusive flowerCourt puddle reflections + thunder sky flash-white +
    /// snow-peak alpenglow polish + hoop/backboard climbing vines.
    /// GRK-21 strengthens puddle ripple normal mapping (AiBA/PuddleRipple) and climbing vines
    /// on the BACK of the backboard + hoop posts (zero clip through board/rim).
    /// Composes with GRK-01 <see cref="TianshanWeatherController"/> /
    /// <see cref="TianshanBloomAndDandelionController"/> (PIT-04: no second weather /
    /// thunder / rainbow / bloom controller). Does NOT fight GRK-18 wet-film overlay
    /// (puddles stay here; wet film stays GRK-18). Does NOT wire ProgressiveVenuesEvolution.
    /// Auto-mounts when ActiveVenue is FlowerCourt. Composes with GRK-05 FilmicGrade.
    /// Web refs (frozen 71d3509 / v2.49.16): meadow liquid field is continuous — Unity uses
    /// 8-pool proxy + procedural ripple normals (honest residual, not waterGLSL/SSR).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TianshanPuddleAndAlpenglowFx : MonoBehaviour
    {
        // Web meadow-court.js pools: [cx, cz, rx, rz]
        private static readonly Vector4[] PoolDefs =
        {
            new Vector4(-1.20f, -6.8f, 1.34f, 0.76f),
            new Vector4(2.13f, -4.1f, 1.22f, 0.55f),
            new Vector4(-3.4f, -1.9f, 1.20f, 0.74f),
            new Vector4(0.56f, 0.8f, 1.34f, 0.66f),
            new Vector4(5.8f, 4.6f, 1.35f, 0.68f),
            new Vector4(-5.9f, 7.7f, 1.02f, 0.71f),
            new Vector4(1.8f, 13.2f, 1.50f, 0.67f),
            new Vector4(-0.55f, 17.1f, 1.09f, 0.81f),
        };

        private const float BoardZ = -8.62f;
        // GRK-21: back face sits behind the board plane (court is +Z); keep clear of glass.
        private const float BoardBackZ = BoardZ - 0.10f;
        private const float BoardFrontZ = BoardZ + 0.04f;
        private const float PuddleY = 0.085f; // raised vs GRK-12 0.045 so meadow ground does not eat discs
        private const float RippleY = 0.090f;
        private const float HoopY = 3.05f;
        private const float HoopZ = -8f;
        // Hoop support posts (procedural proxies — outside rim/board volumes).
        private const float PostLeftX = -1.05f;
        private const float PostRightX = 1.05f;
        private const float PostZ = BoardZ - 0.28f;
        private VenuePresetManager manager;
        private TrainingGymRackRushDriver liveDriver;
        private TianshanWeatherController weather;
        private TianshanBloomAndDandelionController bloom;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceRebuild;
        private bool built;
        private bool forceActive;
        private bool lastPaused;
        private bool thunderHooked;

        private GameObject root;
        private GameObject puddlesGroup;
        private GameObject vinesGroup;
        private GameObject alpenglowGroup;
        private GameObject flashGroup;

        private readonly List<MeshRenderer> puddleRenderers = new List<MeshRenderer>(8);
        private readonly List<Material> puddleMats = new List<Material>(8);
        private readonly List<bool> puddleIsSpecular = new List<bool>(8);
        private readonly List<Transform> rippleRings = new List<Transform>(24);
        private readonly List<Material> rippleMats = new List<Material>(24);
        private readonly List<float> rippleAge = new List<float>(24);
        private readonly List<float> rippleLife = new List<float>(24);
        private readonly List<float> rippleRadius = new List<float>(24);
        private readonly List<Vector3> ripplePos = new List<Vector3>(24);
        private bool usingRippleShader;
        private int backboardBackVineCount;
        private int postVineCount;
        private ParticleSystem dripPs;
        private ParticleSystem splashPs;

        private MeshRenderer flashSkyRenderer;
        private Material flashSkyMat;
        private Light alpenglowKey;
        private Light alpenglowFill;
        private readonly List<MeshRenderer> peakGlowRenderers = new List<MeshRenderer>(4);
        private readonly List<Material> peakGlowMats = new List<Material>(4);
        private readonly List<Transform> vineSegments = new List<Transform>(48);
        private readonly List<Transform> vineBuds = new List<Transform>(64);

        private readonly List<Material> runtimeMats = new List<Material>(64);
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>(16);

        private float clock;
        private float poolClock;
        private float dripClock;
        private float flashBoost; // extra sky-white on thunder (beyond GRK-01 Flash)
        private float wetRead;
        private float rainRead;
        private float flashRead;
        private float rainbowRead;
        private float goldRead;
        private float clearRead;

        public bool IsBuilt => built;
        public bool IsActiveForFlowerCourt => built && root != null && root.activeSelf;
        public int PuddleCount => puddleRenderers.Count;
        public int ClimbingVineCount => vineSegments.Count;
        public int ClimbingBudCount => vineBuds.Count;
        public int BackboardBackVineCount => backboardBackVineCount;
        public int PostVineCount => postVineCount;
        public bool UsesRippleNormalShader => usingRippleShader;
        public bool HasDripSplash => dripPs != null && splashPs != null;
        public bool HasAlpenglowLights => alpenglowKey != null && alpenglowFill != null;
        public bool HasSkyFlashOverlay => flashSkyRenderer != null;
        public bool IsThunderHooked => thunderHooked;
        public float WetRead => wetRead;
        public float RainRead => rainRead;
        public float FlashRead => flashRead;
        public float FlashBoost => flashBoost;
        public float RainbowRead => rainbowRead;
        public float GoldRead => goldRead;
        public float ClearRead => clearRead;
        public bool IsPaused => lastPaused;
        public TianshanWeatherController BoundWeather => weather;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<TianshanPuddleAndAlpenglowFx>() != null) return;
            var host = new GameObject("TianshanPuddleAndAlpenglowFx");
            DontDestroyOnLoad(host);
            host.AddComponent<TianshanPuddleAndAlpenglowFx>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
        }

        private void OnDisable()
        {
            UnhookThunder();
        }

        private void OnDestroy()
        {
            UnhookThunder();
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            ResolveRefs();
            HookThunder();

            VenuePresetKind active = forceActive
                ? VenuePresetKind.FlowerCourt
                : (manager != null ? manager.ActiveVenue : lastVenue);
            bool want = active == VenuePresetKind.FlowerCourt;

            if (forceRebuild || active != lastVenue)
            {
                lastVenue = active;
                forceRebuild = false;
                if (want) EnsureBuiltAndShow();
                else Hide();
            }

            if (!want || !built) return;

            SyncPause();
            if (lastPaused) return;

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            clock += dt;
            ReadWeather();
            StepPuddles(dt);
            StepRipples(dt);
            StepDrips(dt);
            StepFlash(dt);
            StepAlpenglow(dt);
            StepClimbingVines(dt);
        }

        public void ForceActivateForVerify(Transform parent = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.FlowerCourt;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
        }

        public void BindWeatherForVerify(TianshanWeatherController w)
        {
            weather = w;
            HookThunder();
            ReadWeather();
        }

        public void RequestRebuild()
        {
            forceRebuild = true;
            TeardownVisuals();
            built = false;
        }

        /// <summary>GRK-22 verifier: hide with particle Stop/Clear.</summary>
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
            SetPsPaused(dripPs, paused);
            SetPsPaused(splashPs, paused);
        }

        public void ResetOnSwitch()
        {
            clock = 0f;
            poolClock = 0f;
            dripClock = 0f;
            flashBoost = 0f;
            ClearRipples();
            if (dripPs != null) dripPs.Clear(true);
            if (splashPs != null) splashPs.Clear(true);
            ReadWeather();
            StepPuddles(0f);
            StepFlash(0f);
            StepAlpenglow(0f);
            StepClimbingVines(0f);
        }

        public void StepTime(float dt)
        {
            if (!built) return;
            dt = Mathf.Max(0f, dt);
            clock += dt;
            ReadWeather();
            StepPuddles(dt);
            StepRipples(dt);
            StepDrips(dt);
            StepFlash(dt);
            StepAlpenglow(dt);
            StepClimbingVines(dt);
            if (dripPs != null) dripPs.Simulate(dt, true, false, true);
            if (splashPs != null) splashPs.Simulate(dt, true, false, true);
        }

        public void ForceLookClear()
        {
            // Verify helper: leave weather as-is; only zero local flash boost.
            flashBoost = 0f;
            StepFlash(0f);
            StepPuddles(0f);
            StepAlpenglow(0f);
        }

        public void ForceThunderFlashWhite(float power = 1.4f)
        {
            flashBoost = Mathf.Max(flashBoost, Mathf.Clamp(power, 0.4f, 2.2f));
            StepFlash(0f);
        }

        private void EnsureBuiltAndShow(Transform parent = null)
        {
            if (!built) BuildVisuals(parent);
            else if (parent != null && root != null && root.transform.parent != parent)
                root.transform.SetParent(parent, true);
            if (root != null) root.SetActive(true);
            AttachUnderVenueRootIfPossible();
        }

        private void Hide()
        {
            // GRK-22: deactivate + Stop/Clear residual particles / lights
            GrkVenueFxLifecycle.HideRoot(root);
        }

        private void ResolveRefs()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (weather == null)
                weather = FindFirstObjectByType<TianshanWeatherController>();
            if (bloom == null)
                bloom = FindFirstObjectByType<TianshanBloomAndDandelionController>();
        }

        private void AttachUnderVenueRootIfPossible()
        {
            if (root == null || manager == null) return;
            // Prefer same venue root GRK-01 uses (customVenueRoot under manager).
            Transform venue = null;
            if (weather != null)
            {
                var t = weather.transform;
                if (t.name.IndexOf("FlowerCourt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.name.IndexOf("Tianshan", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.name.IndexOf("Venue_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    venue = t;
            }
            if (venue == null && manager.transform != null)
            {
                for (int i = 0; i < manager.transform.childCount; i++)
                {
                    var c = manager.transform.GetChild(i);
                    if (c.name.IndexOf("FlowerCourt", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        venue = c;
                        break;
                    }
                }
            }
            if (venue != null && root.transform.parent != venue)
                root.transform.SetParent(venue, true);
        }

        private void SyncPause()
        {
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) SetPaused(paused);
        }

        private void HookThunder()
        {
            if (weather == null || thunderHooked) return;
            weather.OnThunderFlash += HandleThunderFlash;
            thunderHooked = true;
        }

        private void UnhookThunder()
        {
            if (weather != null && thunderHooked)
                weather.OnThunderFlash -= HandleThunderFlash;
            thunderHooked = false;
        }

        private void HandleThunderFlash()
        {
            // Strengthen sky flash-white on top of GRK-01 bolt/ambient — do not replace their bolt.
            float power = 1.15f + (weather != null ? weather.Flash * 0.55f : 0.4f);
            flashBoost = Mathf.Max(flashBoost, power);
        }

        private void ReadWeather()
        {
            if (weather == null)
            {
                weather = FindFirstObjectByType<TianshanWeatherController>();
                HookThunder();
            }
            if (weather == null) return;
            wetRead = weather.Wet;
            rainRead = weather.Rain;
            flashRead = weather.Flash;
            rainbowRead = weather.Rainbow;
            goldRead = weather.Gold;
            clearRead = weather.Clear;
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            root = new GameObject("GRK12_TianshanPuddleAlpenglowRoot");
            if (parent != null)
                root.transform.SetParent(parent, false);
            else
                DontDestroyOnLoad(root);

            BuildPuddles();
            BuildRipplePool();
            BuildDripSplash();
            BuildSkyFlashOverlay();
            BuildAlpenglow();
            BuildClimbingVines();

            built = true;
            Debug.Log(
                $"[GRK-12/21] puddle/alpenglow built: puddles={PuddleCount} vines={ClimbingVineCount} " +
                $"buds={ClimbingBudCount} backVines={BackboardBackVineCount} postVines={PostVineCount} " +
                $"rippleShader={(UsesRippleNormalShader ? 1 : 0)} drips={(HasDripSplash ? 1 : 0)} " +
                $"alpenglow={(HasAlpenglowLights ? 1 : 0)} skyFlash={(HasSkyFlashOverlay ? 1 : 0)} " +
                $"(hooks GRK-01 weather, no second weather; puddles≠GRK-18 wet-film)");
        }

        private void BuildPuddles()
        {
            puddlesGroup = new GameObject("GRK12_CourtPuddles");
            puddlesGroup.transform.SetParent(root.transform, false);
            puddleRenderers.Clear();
            puddleMats.Clear();
            puddleIsSpecular.Clear();

            Shader rippleSh = Resources.Load<Shader>("AiBA/Shaders/AiBAPuddleRipple")
                              ?? Shader.Find("AiBA/PuddleRipple");
            Shader fallback = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color")
                              ?? Shader.Find("Universal Render Pipeline/Unlit");
            usingRippleShader = rippleSh != null;
            Shader baseSh = usingRippleShader ? rippleSh : fallback;
            if (!usingRippleShader)
                Debug.LogWarning("[GRK-21] AiBA/PuddleRipple not found — falling back to Sprites/Default");

            for (int i = 0; i < PoolDefs.Length; i++)
            {
                Vector4 p = PoolDefs[i];
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"puddle_{i}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(puddlesGroup.transform, false);
                // Raised Y (GRK-21) so meadow ground / APlus turf does not swallow the disc.
                go.transform.localPosition = new Vector3(p.x, PuddleY, p.y);
                go.transform.localRotation = Quaternion.Euler(90f, i * 17.3f, 0f);
                go.transform.localScale = new Vector3(p.z * 2.15f, p.w * 2.15f, 1f);

                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(baseSh);
                if (usingRippleShader)
                {
                    mat.SetColor("_Color", new Color(0.42f, 0.60f, 0.74f, 0.78f));
                    mat.SetFloat("_RippleStrength", 2.0f);
                    mat.SetFloat("_RippleSpeed", 2.6f);
                    mat.SetFloat("_RippleScale", 9.5f + (i % 3) * 1.1f);
                    mat.SetFloat("_Wet", 0f);
                    mat.SetFloat("_Rain", 0f);
                    mat.SetFloat("_FresnelPower", 2.15f);
                }
                else
                {
                    mat.color = new Color(0.62f, 0.74f, 0.86f, 0f);
                }
                TrackMat(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
                puddleRenderers.Add(mr);
                puddleMats.Add(mat);
                puddleIsSpecular.Add(false);

                // Specular highlight disc (sky mirror proxy) — keep simple unlit so it stacks.
                var hi = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hi.name = $"puddle_specular_{i}";
                Object.DestroyImmediate(hi.GetComponent<Collider>());
                hi.transform.SetParent(go.transform, false);
                hi.transform.localPosition = new Vector3(0f, 0f, -0.003f);
                hi.transform.localRotation = Quaternion.identity;
                hi.transform.localScale = new Vector3(0.48f, 0.32f, 1f);
                var hmr = hi.GetComponent<MeshRenderer>();
                var hmat = new Material(fallback);
                hmat.color = new Color(0.86f, 0.93f, 1f, 0f);
                TrackMat(hmat);
                hmr.sharedMaterial = hmat;
                hmr.shadowCastingMode = ShadowCastingMode.Off;
                hmr.receiveShadows = false;
                puddleRenderers.Add(hmr);
                puddleMats.Add(hmat);
                puddleIsSpecular.Add(true);
            }
        }

        private void BuildRipplePool()
        {
            ClearRipples();
            rippleMats.Clear();
            // Prebuild expanding ring quads — GRK-21 uses additive-ish bright rings above puddles.
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            for (int i = 0; i < 28; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"ripple_{i}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(puddlesGroup.transform, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                go.SetActive(false);
                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(sh);
                // Thin bright ring: mostly transparent center via alpha only (still a quad proxy).
                mat.color = new Color(0.78f, 0.90f, 0.98f, 0.55f);
                TrackMat(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                rippleRings.Add(go.transform);
                rippleMats.Add(mat);
                rippleAge.Add(0f);
                rippleLife.Add(0.4f);
                rippleRadius.Add(0.2f);
                ripplePos.Add(Vector3.zero);
            }
        }

        private void BuildDripSplash()
        {
            dripPs = MakeDropPs("GRK12_BoardDrips", new Color(0.72f, 0.82f, 0.86f, 0.75f), 48);
            dripPs.transform.SetParent(root.transform, false);
            dripPs.transform.localPosition = new Vector3(0f, 4.05f, BoardZ + 0.05f);

            splashPs = MakeDropPs("GRK12_PuddleSplash", new Color(0.84f, 0.90f, 0.92f, 0.7f), 96);
            splashPs.transform.SetParent(root.transform, false);
            splashPs.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        }

        private ParticleSystem MakeDropPs(string name, Color col, int max)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 0.9f;
            main.startSpeed = 0.2f;
            main.startSize = 0.035f;
            // PIT-01: ParticleSystem startColor is Color (float) on main module — OK.
            // Particle.startColor assignments elsewhere must use Color32.
            main.startColor = col;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.1f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.8f, 0.05f, 0.2f);

            var colMod = ps.colorOverLifetime;
            colMod.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0.4f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colMod.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var mat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                   ?? Shader.Find("Sprites/Default")
                                   ?? Shader.Find("Unlit/Color"));
            ParticleSoftTextureUtil.BindSoftAdditive(mat);
            mat.color = col;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            TrackMat(mat);
            renderer.sharedMaterial = mat;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private void BuildSkyFlashOverlay()
        {
            flashGroup = new GameObject("GRK12_ThunderSkyFlash");
            flashGroup.transform.SetParent(root.transform, false);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "skyFlashWhite";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(flashGroup.transform, false);
            // Far sky plate behind peaks — brightens on thunder only.
            go.transform.localPosition = new Vector3(0f, 42f, -160f);
            go.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            go.transform.localScale = new Vector3(220f, 90f, 1f);

            flashSkyRenderer = go.GetComponent<MeshRenderer>();
            flashSkyMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            flashSkyMat.color = new Color(0.92f, 0.96f, 1f, 0f);
            TrackMat(flashSkyMat);
            flashSkyRenderer.sharedMaterial = flashSkyMat;
            flashSkyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            flashSkyRenderer.receiveShadows = false;
            flashSkyRenderer.enabled = false;
        }

        private void BuildAlpenglow()
        {
            alpenglowGroup = new GameObject("GRK12_AlpenglowPolish");
            alpenglowGroup.transform.SetParent(root.transform, false);

            var keyGo = new GameObject("alpenglowKey");
            keyGo.transform.SetParent(alpenglowGroup.transform, false);
            keyGo.transform.position = new Vector3(-48f, 62f, -210f);
            keyGo.transform.LookAt(new Vector3(0f, 48f, -260f));
            alpenglowKey = keyGo.AddComponent<Light>();
            alpenglowKey.type = LightType.Directional;
            alpenglowKey.color = new Color(1f, 0.62f, 0.28f);
            alpenglowKey.intensity = 0f;
            alpenglowKey.shadows = LightShadows.None;

            var fillGo = new GameObject("alpenglowFill");
            fillGo.transform.SetParent(alpenglowGroup.transform, false);
            fillGo.transform.position = new Vector3(12f, 38f, -180f);
            alpenglowFill = fillGo.AddComponent<Light>();
            alpenglowFill.type = LightType.Point;
            alpenglowFill.range = 220f;
            alpenglowFill.color = new Color(1f, 0.72f, 0.38f);
            alpenglowFill.intensity = 0f;
            alpenglowFill.shadows = LightShadows.None;

            // Soft golden diffuse planes near far peaks (polish layer; GRK-01 still owns _GoldPhase).
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            Vector3[] glowPos =
            {
                new Vector3(-22f, 46f, -210f),
                new Vector3(16f, 52f, -225f),
                new Vector3(-4f, 58f, -238f),
            };
            for (int i = 0; i < glowPos.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"peakGoldDiffuse_{i}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(alpenglowGroup.transform, false);
                go.transform.position = glowPos[i];
                go.transform.LookAt(new Vector3(0f, 30f, 0f));
                go.transform.localScale = new Vector3(56f + i * 10f, 28f + i * 6f, 1f);
                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(sh);
                mat.color = new Color(1f, 0.68f, 0.28f, 0f);
                TrackMat(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
                peakGlowRenderers.Add(mr);
                peakGlowMats.Add(mat);
            }
        }

        private void BuildClimbingVines()
        {
            // GRK-01 already places discrete board/rim/support flowers.
            // GRK-21 strengthens 蔓生 on the BACK of the backboard + hoop posts, with
            // offsets that stay clear of board glass / rim tube (zero clip intent).
            vinesGroup = new GameObject("GRK12_ClimbingVines");
            vinesGroup.transform.SetParent(root.transform, false);
            vineSegments.Clear();
            vineBuds.Clear();
            backboardBackVineCount = 0;
            postVineCount = 0;

            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            var stemMat = new Material(sh) { color = new Color(0.24f, 0.46f, 0.20f, 0.98f) };
            TrackMat(stemMat);
            Color[] budColors =
            {
                new Color(0.94f, 0.38f, 0.52f, 1f),
                new Color(0.96f, 0.80f, 0.26f, 1f),
                new Color(0.58f, 0.40f, 0.94f, 1f),
                new Color(0.96f, 0.55f, 0.20f, 1f),
                new Color(0.98f, 0.92f, 0.95f, 1f),
            };

            int before = vineSegments.Count;

            // === BACK of backboard (GRK-21 primary evidence) ===
            // Top back edge
            BuildVineStrand(
                new Vector3(-0.92f, 4.12f, BoardBackZ),
                new Vector3(0.92f, 4.12f, BoardBackZ),
                12, stemMat, budColors, 10, curl: 0.055f, stemRadius: 0.028f, budChance: 0.85f);
            // Left back vertical
            BuildVineStrand(
                new Vector3(-0.98f, 2.95f, BoardBackZ),
                new Vector3(-0.98f, 4.14f, BoardBackZ),
                9, stemMat, budColors, 11, curl: 0.04f, stemRadius: 0.026f, budChance: 0.9f);
            // Right back vertical
            BuildVineStrand(
                new Vector3(0.98f, 2.95f, BoardBackZ),
                new Vector3(0.98f, 4.14f, BoardBackZ),
                9, stemMat, budColors, 12, curl: 0.04f, stemRadius: 0.026f, budChance: 0.9f);
            // Bottom back edge (under board, still behind glass)
            BuildVineStrand(
                new Vector3(-0.85f, 3.02f, BoardBackZ),
                new Vector3(0.85f, 3.02f, BoardBackZ),
                8, stemMat, budColors, 13, curl: 0.035f, stemRadius: 0.024f, budChance: 0.75f);
            // Diagonal cross on back face (reads as climbing lattice)
            BuildVineStrand(
                new Vector3(-0.90f, 3.10f, BoardBackZ),
                new Vector3(0.90f, 4.05f, BoardBackZ),
                10, stemMat, budColors, 14, curl: 0.06f, stemRadius: 0.022f, budChance: 0.7f);
            BuildVineStrand(
                new Vector3(0.90f, 3.10f, BoardBackZ),
                new Vector3(-0.90f, 4.05f, BoardBackZ),
                10, stemMat, budColors, 15, curl: 0.06f, stemRadius: 0.022f, budChance: 0.7f);
            backboardBackVineCount = vineSegments.Count - before;

            // === Front edge accents (lighter; stay OUTSIDE board front plane) ===
            BuildVineStrand(
                new Vector3(-0.95f, 4.10f, BoardFrontZ),
                new Vector3(0.95f, 4.10f, BoardFrontZ),
                8, stemMat, budColors, 0, curl: 0.03f, stemRadius: 0.022f, budChance: 0.55f);
            BuildVineStrand(
                new Vector3(-1.00f, 3.05f, BoardFrontZ),
                new Vector3(-1.00f, 4.12f, BoardFrontZ),
                6, stemMat, budColors, 1, curl: 0.028f, stemRadius: 0.02f, budChance: 0.5f);
            BuildVineStrand(
                new Vector3(1.00f, 3.05f, BoardFrontZ),
                new Vector3(1.00f, 4.12f, BoardFrontZ),
                6, stemMat, budColors, 2, curl: 0.028f, stemRadius: 0.02f, budChance: 0.5f);

            // === Hoop posts (GRK-21) — climb outside the rim cylinder ===
            int postBefore = vineSegments.Count;
            // Left post: ground → board bottom-left (behind board)
            BuildVineStrand(
                new Vector3(PostLeftX, 0.35f, PostZ),
                new Vector3(PostLeftX + 0.08f, 3.05f, BoardBackZ - 0.02f),
                14, stemMat, budColors, 20, curl: 0.07f, stemRadius: 0.032f, budChance: 0.8f);
            // Right post
            BuildVineStrand(
                new Vector3(PostRightX, 0.35f, PostZ),
                new Vector3(PostRightX - 0.08f, 3.05f, BoardBackZ - 0.02f),
                14, stemMat, budColors, 21, curl: 0.07f, stemRadius: 0.032f, budChance: 0.8f);
            // Secondary spiral wraps around each post mid-height
            BuildVineStrand(
                new Vector3(PostLeftX - 0.06f, 1.2f, PostZ + 0.05f),
                new Vector3(PostLeftX + 0.06f, 2.6f, PostZ - 0.05f),
                7, stemMat, budColors, 22, curl: 0.09f, stemRadius: 0.024f, budChance: 0.85f);
            BuildVineStrand(
                new Vector3(PostRightX + 0.06f, 1.2f, PostZ + 0.05f),
                new Vector3(PostRightX - 0.06f, 2.6f, PostZ - 0.05f),
                7, stemMat, budColors, 23, curl: 0.09f, stemRadius: 0.024f, budChance: 0.85f);
            postVineCount = vineSegments.Count - postBefore;

            // Rim garland — OUTSIDE the rim tube (radius 0.32 → place at 0.38) so no rim clip.
            const float rimR = 0.38f;
            for (int i = 0; i < 10; i++)
            {
                float a0 = Mathf.PI + i / 10f * Mathf.PI;
                float a1 = Mathf.PI + (i + 1) / 10f * Mathf.PI;
                Vector3 p0 = new Vector3(rimR * Mathf.Cos(a0), HoopY + 0.035f, HoopZ + rimR * Mathf.Sin(a0));
                Vector3 p1 = new Vector3(rimR * Mathf.Cos(a1), HoopY + 0.035f, HoopZ + rimR * Mathf.Sin(a1));
                BuildVineStrand(p0, p1, 2, stemMat, budColors, 3 + i, curl: 0.02f, stemRadius: 0.018f, budChance: 0.65f);
            }
        }

        private void BuildVineStrand(
            Vector3 a, Vector3 b, int segs, Material stemMat, Color[] budColors, int seed,
            float curl = 0.045f, float stemRadius = 0.025f, float budChance = 0.7f)
        {
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                Vector3 p0 = Vector3.Lerp(a, b, t0);
                Vector3 p1 = Vector3.Lerp(a, b, t1);
                // Slight curl so it reads as vine, not a straight rail.
                Vector3 mid = Vector3.Lerp(p0, p1, 0.5f);
                Vector3 delta = p1 - p0;
                Vector3 side = Vector3.Cross(delta.normalized, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();
                float wobble = (Hash01(seed * 17.1f + i * 3.7f) - 0.5f) * 2f * curl;
                mid += side * wobble + Vector3.up * (Hash01(seed + i * 0.37f) - 0.5f) * curl * 0.6f;

                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = $"vine_stem_{seed}_{i}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(vinesGroup.transform, false);
                go.transform.position = mid;
                go.transform.up = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector3.up;
                float len = Mathf.Max(0.04f, delta.magnitude * 0.92f);
                go.transform.localScale = new Vector3(stemRadius, len * 0.5f, stemRadius);
                go.GetComponent<MeshRenderer>().sharedMaterial = stemMat;
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                vineSegments.Add(go.transform);

                if (Hash01(seed * 9.1f + i * 1.7f) < budChance)
                {
                    var bud = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bud.name = $"vine_bud_{seed}_{i}";
                    Object.DestroyImmediate(bud.GetComponent<Collider>());
                    bud.transform.SetParent(vinesGroup.transform, false);
                    Vector3 outward = new Vector3(mid.x, 0f, 0f);
                    if (outward.sqrMagnitude < 1e-4f) outward = side;
                    outward.Normalize();
                    // Keep buds slightly off the stem — never push into board glass (+Z toward court from back).
                    bud.transform.position = mid + outward * (stemRadius + 0.035f) + Vector3.up * 0.02f;
                    bud.transform.localScale = Vector3.one * 0.078f;
                    var bmat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
                    bmat.color = budColors[(seed + i) % budColors.Length];
                    TrackMat(bmat);
                    bud.GetComponent<MeshRenderer>().sharedMaterial = bmat;
                    bud.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    vineBuds.Add(bud.transform);

                    // Occasional second flower for denser GRK-21 evidence.
                    if (Hash01(seed * 5.3f + i * 2.9f) > 0.55f)
                    {
                        var bud2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        bud2.name = $"vine_bud2_{seed}_{i}";
                        Object.DestroyImmediate(bud2.GetComponent<Collider>());
                        bud2.transform.SetParent(vinesGroup.transform, false);
                        bud2.transform.position = mid - outward * (stemRadius + 0.03f) + Vector3.up * 0.01f;
                        bud2.transform.localScale = Vector3.one * 0.055f;
                        var bmat2 = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
                        bmat2.color = budColors[(seed + i + 2) % budColors.Length];
                        TrackMat(bmat2);
                        bud2.GetComponent<MeshRenderer>().sharedMaterial = bmat2;
                        bud2.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        vineBuds.Add(bud2.transform);
                    }
                }
            }
        }

        private void StepPuddles(float dt)
        {
            float wet = wetRead;
            float rain = rainRead;
            // Match Web poolLiquidAt visibility: wet softstep. GRK-21: stronger mid-wet so rain frame reads.
            float vis = Mathf.SmoothStep(0.03f, 0.70f, wet);
            for (int i = 0; i < puddleMats.Count; i++)
            {
                var mat = puddleMats[i];
                if (mat == null) continue;
                bool specular = i < puddleIsSpecular.Count && puddleIsSpecular[i];
                if (specular)
                {
                    float a = vis * (0.34f + 0.66f * wet) * (0.50f + 0.50f * clearRead);
                    Color c = Color.Lerp(new Color(0.70f, 0.80f, 0.90f), new Color(0.95f, 0.98f, 1f), clearRead);
                    c.a = a;
                    mat.color = c;
                    if (i < puddleRenderers.Count && puddleRenderers[i] != null)
                        puddleRenderers[i].enabled = c.a > 0.02f;
                }
                else if (usingRippleShader && mat.HasProperty("_Wet"))
                {
                    float a = vis * (0.62f + 0.48f * wet);
                    // Darken under heavy rain; keep cool water tint.
                    Color c = Color.Lerp(new Color(0.52f, 0.66f, 0.76f), new Color(0.40f, 0.54f, 0.64f), wet);
                    c *= Mathf.Lerp(1f, 0.86f, rain);
                    c.a = a;
                    mat.SetColor("_Color", c);
                    mat.SetFloat("_Wet", Mathf.Clamp01(wet));
                    mat.SetFloat("_Rain", Mathf.Clamp01(rain));
                    // Ripple normals strengthen with rain; still visible at mid wet.
                    mat.SetFloat("_RippleStrength", Mathf.Lerp(0.55f, 2.15f, Mathf.Clamp01(rain * 0.9f + wet * 0.45f)));
                    mat.SetFloat("_RippleSpeed", Mathf.Lerp(1.2f, 3.4f, rain));
                    if (i < puddleRenderers.Count && puddleRenderers[i] != null)
                        puddleRenderers[i].enabled = a > 0.02f;
                }
                else
                {
                    float a = vis * (0.42f + 0.55f * wet);
                    Color c = Color.Lerp(new Color(0.55f, 0.66f, 0.74f), new Color(0.48f, 0.58f, 0.66f), wet);
                    c *= Mathf.Lerp(1f, 0.82f, rain);
                    c.a = a;
                    mat.color = c;
                    if (i < puddleRenderers.Count && puddleRenderers[i] != null)
                        puddleRenderers[i].enabled = c.a > 0.02f;
                }
            }

            // Spawn rain ripples into pools (Web poolClock).
            if (rain > 0.02f && wet > 0.09f)
            {
                poolClock += dt * rain * Mathf.SmoothStep(0.09f, 0.67f, wet) * 18f;
                while (poolClock >= 1f)
                {
                    poolClock -= 1f;
                    int idx = Mathf.Clamp(Mathf.FloorToInt(Hash01(clock * 17.1f + poolClock) * PoolDefs.Length), 0, PoolDefs.Length - 1);
                    Vector4 p = PoolDefs[idx];
                    float ang = Hash01(clock * 9.3f + idx) * Mathf.PI * 2f;
                    float d = Mathf.Sqrt(Hash01(clock * 5.7f + idx * 3.1f)) * 0.63f;
                    float x = p.x + p.z * d * Mathf.Cos(ang);
                    float z = p.y + p.w * d * Mathf.Sin(ang);
                    SpawnRipple(new Vector3(x, RippleY, z), 0.10f + Hash01(ang) * 0.16f, 0.34f + Hash01(z) * 0.28f);
                }
            }
        }

        private void SpawnRipple(Vector3 pos, float radius, float life)
        {
            int slot = -1;
            for (int i = 0; i < rippleRings.Count; i++)
            {
                if (rippleRings[i] == null) continue;
                if (!rippleRings[i].gameObject.activeSelf) { slot = i; break; }
            }
            if (slot < 0) return;
            ripplePos[slot] = pos;
            rippleRadius[slot] = radius;
            rippleLife[slot] = Mathf.Max(0.15f, life);
            rippleAge[slot] = 0f;
            rippleRings[slot].gameObject.SetActive(true);
            rippleRings[slot].position = pos;
            rippleRings[slot].localScale = new Vector3(radius * 0.22f, radius * 0.22f, 1f);
        }

        private void StepRipples(float dt)
        {
            for (int i = 0; i < rippleRings.Count; i++)
            {
                if (rippleRings[i] == null || !rippleRings[i].gameObject.activeSelf) continue;
                rippleAge[i] += dt;
                float t = rippleAge[i] / Mathf.Max(0.01f, rippleLife[i]);
                if (t >= 1f)
                {
                    rippleRings[i].gameObject.SetActive(false);
                    continue;
                }
                float fade = 1f - Mathf.SmoothStep(0.40f, 1f, t);
                float radius = rippleRadius[i] * (0.18f + 0.92f * t);
                // Keep rings sitting on the raised puddle plane (GRK-21).
                rippleRings[i].position = new Vector3(ripplePos[i].x, RippleY + 0.004f, ripplePos[i].z);
                rippleRings[i].localScale = new Vector3(radius, radius, 1f);
                Material mat = (i < rippleMats.Count) ? rippleMats[i] : null;
                if (mat == null)
                {
                    var mr = rippleRings[i].GetComponent<MeshRenderer>();
                    mat = mr != null ? mr.sharedMaterial : null;
                }
                if (mat != null)
                {
                    Color c = mat.color;
                    c.a = 0.55f * fade * Mathf.Clamp01(wetRead * 1.25f + rainRead * 0.25f);
                    mat.color = c;
                }
            }
        }

        private void StepDrips(float dt)
        {
            if (dripPs == null) return;
            float wet = wetRead;
            float rain = rainRead;
            dripClock += dt * Mathf.SmoothStep(0.035f, 0.8f, wet) * (2.1f + rain * 11f);
            var em = dripPs.emission;
            float rate = (wet > 0.05f) ? Mathf.Lerp(0f, 18f, Mathf.SmoothStep(0.05f, 0.7f, wet)) * (0.4f + rain * 1.6f) : 0f;
            em.rateOverTime = rate;
            if (rate > 0.5f && !dripPs.isPlaying) dripPs.Play();
            if (rate < 0.1f && dripPs.isPlaying) dripPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (splashPs != null)
            {
                var sem = splashPs.emission;
                float srate = rain * Mathf.SmoothStep(0.1f, 0.7f, wet) * 22f;
                sem.rateOverTime = srate;
                if (srate > 0.5f && !splashPs.isPlaying) splashPs.Play();
                if (srate < 0.1f && splashPs.isPlaying) splashPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void StepFlash(float dt)
        {
            // Decay local boost; also lift from live GRK-01 Flash so verify without event still shows white sky.
            flashBoost = Mathf.Max(0f, flashBoost - dt * 2.8f);
            float combined = Mathf.Max(flashBoost, flashRead * 1.25f);
            if (flashSkyMat != null)
            {
                float a = Mathf.Clamp01(combined * 0.92f);
                flashSkyMat.color = new Color(0.93f, 0.97f, 1f, a);
                if (flashSkyRenderer != null)
                    flashSkyRenderer.enabled = a > 0.03f;
            }
            if (combined > 0.08f)
            {
                // Extra ambient lift (GRK-01 already lifts a bit; this is the white sky punch).
                RenderSettings.ambientLight = Color.Lerp(
                    RenderSettings.ambientLight,
                    new Color(0.78f, 0.86f, 1f),
                    Mathf.Clamp01(combined * 0.45f));
            }
        }

        private void StepAlpenglow(float dt)
        {
            float gold = goldRead;
            float clear = clearRead;
            float strength = gold * Mathf.Lerp(0.55f, 1f, clear);

            if (alpenglowKey != null)
            {
                alpenglowKey.intensity = strength * 1.35f;
                alpenglowKey.color = Color.Lerp(new Color(1f, 0.78f, 0.48f), new Color(1f, 0.52f, 0.18f), gold);
                // Follow GRK-01 sun when available.
                if (weather != null)
                {
                    Vector3 sun = weather.SampleSunDirection();
                    if (sun.sqrMagnitude > 1e-4f)
                        alpenglowKey.transform.rotation = Quaternion.LookRotation(-sun);
                }
            }
            if (alpenglowFill != null)
                alpenglowFill.intensity = strength * 70f;

            for (int i = 0; i < peakGlowMats.Count; i++)
            {
                var mat = peakGlowMats[i];
                if (mat == null) continue;
                float a = strength * (0.10f + 0.06f * i);
                Color c = Color.Lerp(new Color(1f, 0.78f, 0.42f), new Color(1f, 0.48f, 0.16f), gold);
                c.a = a;
                mat.color = c;
                if (i < peakGlowRenderers.Count && peakGlowRenderers[i] != null)
                    peakGlowRenderers[i].enabled = a > 0.02f;
            }
        }

        private void StepClimbingVines(float dt)
        {
            // Reveal climbing vines with bloom/shot progress when bloom exists; else with clear weather.
            float reveal = 0.35f;
            if (bloom != null)
                reveal = Mathf.Clamp01(0.2f + bloom.RevealProgress * 0.85f);
            else
                reveal = Mathf.Clamp01(0.25f + clearRead * 0.7f + goldRead * 0.2f);

            int vineShow = Mathf.RoundToInt(vineSegments.Count * reveal);
            for (int i = 0; i < vineSegments.Count; i++)
            {
                if (vineSegments[i] == null) continue;
                bool on = i < vineShow;
                if (vineSegments[i].gameObject.activeSelf != on)
                    vineSegments[i].gameObject.SetActive(on);
            }

            int budShow = Mathf.RoundToInt(vineBuds.Count * reveal);
            for (int i = 0; i < vineBuds.Count; i++)
            {
                if (vineBuds[i] == null) continue;
                bool on = i < budShow;
                if (vineBuds[i].gameObject.activeSelf != on)
                    vineBuds[i].gameObject.SetActive(on);
                if (on)
                {
                    float pulse = 0.078f + 0.018f * Mathf.Sin(clock * 2.4f + i * 0.55f);
                    vineBuds[i].localScale = Vector3.one * pulse;
                }
            }
        }

        private void ClearRipples()
        {
            for (int i = 0; i < rippleRings.Count; i++)
            {
                if (rippleRings[i] != null)
                    rippleRings[i].gameObject.SetActive(false);
            }
        }

        private void TeardownVisuals()
        {
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
            }
            root = null;
            puddlesGroup = null;
            vinesGroup = null;
            alpenglowGroup = null;
            flashGroup = null;
            dripPs = null;
            splashPs = null;
            flashSkyRenderer = null;
            flashSkyMat = null;
            alpenglowKey = null;
            alpenglowFill = null;
            puddleRenderers.Clear();
            puddleMats.Clear();
            puddleIsSpecular.Clear();
            rippleRings.Clear();
            rippleMats.Clear();
            rippleAge.Clear();
            rippleLife.Clear();
            rippleRadius.Clear();
            ripplePos.Clear();
            peakGlowRenderers.Clear();
            peakGlowMats.Clear();
            vineSegments.Clear();
            vineBuds.Clear();
            usingRippleShader = false;
            backboardBackVineCount = 0;
            postVineCount = 0;

            for (int i = 0; i < runtimeMats.Count; i++)
            {
                if (runtimeMats[i] != null)
                {
                    if (Application.isPlaying) Object.Destroy(runtimeMats[i]);
                    else Object.DestroyImmediate(runtimeMats[i]);
                }
            }
            runtimeMats.Clear();
            for (int i = 0; i < runtimeMeshes.Count; i++)
            {
                if (runtimeMeshes[i] != null)
                {
                    if (Application.isPlaying) Object.Destroy(runtimeMeshes[i]);
                    else Object.DestroyImmediate(runtimeMeshes[i]);
                }
            }
            runtimeMeshes.Clear();
            built = false;
        }

        private void TrackMat(Material m)
        {
            if (m != null) runtimeMats.Add(m);
        }

        private static void SetPsPaused(ParticleSystem ps, bool paused)
        {
            if (ps == null) return;
            if (paused)
            {
                if (ps.isPlaying) ps.Pause(true);
            }
            else if (ps.isPaused) ps.Play(true);
        }

        private static float Hash01(float x)
        {
            float v = Mathf.Sin(x * 127.1f) * 43758.5453123f;
            return v - Mathf.Floor(v);
        }
    }
}
