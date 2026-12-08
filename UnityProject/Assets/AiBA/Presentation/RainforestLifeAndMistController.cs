using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-11 · Exclusive rainforest life &amp; mist port of Web
    /// <c>src/rendering/rainforest.js</c> (frozen 71d3509 / v2.49.16):
    /// slanted canopy Tyndall god-rays, distant waterfall vapor, tropical butterflies,
    /// and canopy-edge night fireflies that only fill gaps left by
    /// <see cref="ProgressiveVenuesEvolutionController"/> (GRK-03 owns forest/hoop firefly
    /// night cycle — PIT-04, no second night controller).
    ///
    /// HARD: keep beams / mist / life outside AGY-S6 broadcast / shot / corner → rim
    /// sightline frusta (cams at (-9.5,4.2,4.5)/(0,2.35,4.6)/(7.4,2.2,-6.5) → rim
    /// (0,3.05,-8.36); corridor box x[-2.2,2.2] y[2.3,4.6] z[-8.2,4.0]).
    /// Auto-mounts when ActiveVenue is Rainforest. Composes with GRK-05 FilmicGrade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RainforestLifeAndMistController : MonoBehaviour
    {
        public static readonly Vector3 Agys6ShotCam = new Vector3(0f, 2.35f, 4.6f);
        public static readonly Vector3 Agys6BroadcastCam = new Vector3(-9.5f, 4.2f, 4.5f);
        public static readonly Vector3 Agys6CornerCam = new Vector3(7.4f, 2.2f, -6.5f);
        public static readonly Vector3 Agys6Rim = new Vector3(0f, 3.05f, -8.36f);

        private static readonly Vector3 WaterfallPos = new Vector3(-12.8f, 7.45f, -56.3f);
        private const float WaterfallYaw = 0.20f;

        private static readonly Vector2[] ButterflyHomes =
        {
            new Vector2(-7.6f, -3.2f),
            new Vector2(7.9f, -5.1f),
        };

        private VenuePresetManager manager;
        private TrainingGymRackRushDriver liveDriver;
        private ProgressiveVenuesEvolutionController progressive;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceRebuild;
        private bool built;
        private bool hasGrk30LifeSilhouette;
        private Mesh butterflyBodyMesh;
        private Mesh poolDiscMesh;
        private bool forceActive;
        private bool lastPaused;

        private GameObject root;
        private GameObject shaftsGroup;
        private GameObject waterfallRoot;
        private GameObject butterfliesRoot;
        private readonly List<Transform> butterflyBodies = new List<Transform>(4);
        private readonly List<Transform> butterflyWingL = new List<Transform>(4);
        private readonly List<Transform> butterflyWingR = new List<Transform>(4);
        private ParticleSystem waterfallMist;
        private ParticleSystem canopyEdgeFireflies;
        private Light waterfallFill;
        private readonly List<Material> runtimeMats = new List<Material>(32);
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>(16);
        private readonly List<Light> shaftSpots = new List<Light>(8);

        private float clock;
        private float dayNight;
        private float fireflyRead;
        private float godRayStrength = 1f;

        public bool IsBuilt => built;
        public bool IsActiveForRainforest => built && root != null && root.activeSelf;
        public int GodRayCount { get; private set; }
        public bool HasWaterfallMist => waterfallMist != null && waterfallRoot != null;
        public int ButterflyCount => butterflyBodies.Count;
        public bool HasGrk30LifeSilhouette => hasGrk30LifeSilhouette && ButterflyCount > 0;
        public bool HasCanopyEdgeFireflies => canopyEdgeFireflies != null;
        public float FireflyRead => fireflyRead;
        public float DayNightRead => dayNight;
        public bool IsPaused => lastPaused;
        public Vector3 WaterfallWorldPosition =>
            waterfallRoot != null ? waterfallRoot.transform.position : WaterfallPos;
        public Vector3 Butterfly0WorldPosition =>
            butterflyBodies.Count > 0
                ? butterflyBodies[0].position
                : new Vector3(ButterflyHomes[0].x, 1.2f, ButterflyHomes[0].y);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<RainforestLifeAndMistController>() != null) return;
            var host = new GameObject("RainforestLifeAndMistController");
            DontDestroyOnLoad(host);
            host.AddComponent<RainforestLifeAndMistController>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
        }

        private void OnDestroy()
        {
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            ResolveRefs();

            VenuePresetKind active = forceActive
                ? VenuePresetKind.Rainforest
                : (manager != null ? manager.ActiveVenue : lastVenue);
            bool want = active == VenuePresetKind.Rainforest;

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
            ReadProgression();
            StepGodRays(dt);
            StepWaterfall(dt);
            StepButterflies(dt);
            StepCanopyEdgeFireflies(dt);
        }

        public void ForceActivateForVerify(Transform parent = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.Rainforest;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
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
            Hide();
        }

        public GameObject FxRoot => root;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(root);

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            SetPsPaused(waterfallMist, paused);
            SetPsPaused(canopyEdgeFireflies, paused);
        }

        public void ResetOnSwitch()
        {
            clock = 0f;
            dayNight = 0f;
            fireflyRead = 0f;
            godRayStrength = 1f;
            if (built)
            {
                StepGodRays(0f);
                StepWaterfall(0f);
                StepButterflies(0f);
                StepCanopyEdgeFireflies(0f);
            }
        }

        public void StepTime(float dt)
        {
            if (!built) return;
            clock += Mathf.Max(0f, dt);
            ReadProgression();
            StepGodRays(dt);
            StepWaterfall(dt);
            StepButterflies(dt);
            StepCanopyEdgeFireflies(dt);
            if (waterfallMist != null) waterfallMist.Simulate(Mathf.Max(0f, dt), true, false, true);
            if (canopyEdgeFireflies != null)
                canopyEdgeFireflies.Simulate(Mathf.Max(0f, dt), true, false, true);
        }

        public void ForceDayLook()
        {
            dayNight = 0f;
            fireflyRead = 0f;
            godRayStrength = 1f;
            StepGodRays(0f);
            StepCanopyEdgeFireflies(0f);
        }

        public void ForceNightFireflyLook(float firefly01 = 1f)
        {
            fireflyRead = Mathf.Clamp01(firefly01);
            dayNight = Mathf.Max(dayNight, 0.85f);
            godRayStrength = Mathf.Lerp(1f, 0.08f, dayNight);
            StepGodRays(0f);
            StepCanopyEdgeFireflies(0f);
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
        }

        private void ResolveRefs()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (progressive == null)
                progressive = FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
        }

        private void SyncPause()
        {
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) SetPaused(paused);
        }

        private void ReadProgression()
        {
            if (progressive == null)
                progressive = FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
            if (progressive != null && progressive.Venue == VenuePresetKind.Rainforest)
            {
                fireflyRead = progressive.Firefly;
                dayNight = Mathf.Max(progressive.Night, progressive.Firefly * 0.85f);
            }
            godRayStrength = Mathf.Lerp(1f, 0.06f, Mathf.Clamp01(dayNight));
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            root = new GameObject("GRK11_RainforestLifeAndMistRoot");
            if (parent != null)
                root.transform.SetParent(parent, false);
            else
                DontDestroyOnLoad(root);

            BuildGodRays();
            BuildWaterfallAndMist();
            BuildButterflies();
            BuildCanopyEdgeFireflies();

            built = true;
            Debug.Log(
                $"[GRK-11] rainforest life/mist built: godRays={GodRayCount} mist={(HasWaterfallMist ? 1 : 0)} " +
                $"butterflies={ButterflyCount} canopyFF={(HasCanopyEdgeFireflies ? 1 : 0)} " +
                "agyS6SightlinesProtected=1");
        }

        private void BuildGodRays()
        {
            shaftsGroup = new GameObject("GRK11_CanopyGodRays");
            shaftsGroup.transform.SetParent(root.transform, false);

            Shader beamShader = Resources.Load<Shader>("AiBA/Shaders/RainforestCanopyGodRay")
                                ?? Shader.Find("AiBA/RainforestCanopyGodRay")
                                ?? Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam")
                                ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (beamShader == null)
            {
                Debug.LogWarning("[GRK-11] canopy god-ray shader missing");
                return;
            }

            var beamMat = new Material(beamShader) { hideFlags = HideFlags.HideAndDontSave };
            if (beamMat.HasProperty("_Strength")) beamMat.SetFloat("_Strength", 0.22f);
            if (beamMat.HasProperty("_WarmBias")) beamMat.SetFloat("_WarmBias", 0.78f);
            if (beamMat.HasProperty("_Color"))
                beamMat.SetColor("_Color", new Color(0.96f, 0.80f, 0.42f, 1f));
            runtimeMats.Add(beamMat);

            var specs = new (Vector3 from, Vector3 to, float topR, float botR)[]
            {
                (new Vector3(-14.5f, 22f, -48f), new Vector3(-11.2f, 4.5f, -42f), 0.9f, 3.8f),
                (new Vector3(-8.5f, 24f, -52f), new Vector3(-6.8f, 5.2f, -38f), 1.0f, 4.2f),
                (new Vector3(10.5f, 23f, -46f), new Vector3(9.2f, 5.0f, -34f), 0.95f, 3.9f),
                (new Vector3(11.8f, 20f, -18f), new Vector3(7.6f, 5.8f, -10.5f), 0.7f, 2.8f),
                (new Vector3(13.2f, 19f, -6f), new Vector3(8.4f, 6.0f, 1.5f), 0.65f, 2.6f),
                (new Vector3(-13.5f, 20.5f, -16f), new Vector3(-9.8f, 6.2f, -11f), 0.7f, 2.7f),
                (new Vector3(-14.2f, 19.5f, -2f), new Vector3(-10.6f, 6.4f, 3.2f), 0.65f, 2.5f),
                (new Vector3(-2.5f, 22f, -14f), new Vector3(1.8f, 7.4f, -6.5f), 0.55f, 2.2f),
            };

            GodRayCount = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                if (!IsBeamSightlineSafe(sp.from, sp.to))
                {
                    Debug.LogWarning($"[GRK-11] skipped god-ray {i}: AGY-S6 sightline conflict");
                    continue;
                }

                Vector3 dir = sp.to - sp.from;
                float len = dir.magnitude;
                if (len < 0.01f) continue;
                Mesh mesh = BuildOpenCylinderMesh(sp.topR, sp.botR, len, 24);
                runtimeMeshes.Add(mesh);

                var go = new GameObject($"GRK11_GodRay_{i}");
                go.transform.SetParent(shaftsGroup.transform, false);
                go.transform.position = (sp.from + sp.to) * 0.5f;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                GodRayCount++;

                AddSunSpot($"GRK11_GodRaySpot_{i}", sp.from, sp.to, 3.2f + (i % 3) * 0.55f, 34f + (i % 2) * 8f);
            }
        }

        public static bool IsBeamSightlineSafe(Vector3 from, Vector3 to)
        {
            for (int s = 0; s <= 10; s++)
            {
                float t = s / 10f;
                Vector3 p = Vector3.Lerp(from, to, t);
                bool inCorridor =
                    p.x >= -2.2f && p.x <= 2.2f &&
                    p.y >= 2.3f && p.y <= 4.6f &&
                    p.z >= -8.2f && p.z <= 4.0f;
                if (inCorridor) return false;

                if (DistancePointToSegment(p, Agys6BroadcastCam, Agys6Rim) < 1.15f && p.y < 6.5f)
                    return false;
                if (DistancePointToSegment(p, Agys6ShotCam, Agys6Rim) < 0.95f && p.y < 6.0f)
                    return false;
                if (DistancePointToSegment(p, Agys6CornerCam, Agys6Rim) < 0.95f && p.y < 5.5f)
                    return false;
            }
            return true;
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float denom = ab.sqrMagnitude;
            if (denom < 1e-6f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / denom);
            return Vector3.Distance(p, a + ab * t);
        }

        private void AddSunSpot(string name, Vector3 pos, Vector3 lookAt, float intensity, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(shaftsGroup.transform, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1.0f, 0.86f, 0.48f);
            light.intensity = intensity;
            light.range = 36f;
            light.spotAngle = angle;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            shaftSpots.Add(light);
        }

        private void BuildWaterfallAndMist()
        {
            waterfallRoot = new GameObject("GRK11_RainforestWaterfall");
            waterfallRoot.transform.SetParent(root.transform, false);
            waterfallRoot.transform.position = WaterfallPos;
            waterfallRoot.transform.rotation = Quaternion.Euler(0f, WaterfallYaw * Mathf.Rad2Deg, 0f);

            Shader sheetShader = Resources.Load<Shader>("AiBA/Shaders/AiBAUnlitColorTransparent")
                                 ?? Shader.Find("AiBA/UnlitColorTransparent")
                                 ?? Shader.Find("Unlit/Color");
            var sheetMat = new Material(sheetShader != null ? sheetShader : Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.62f, 0.82f, 0.78f, 0.62f)
            };
            if (sheetMat.HasProperty("_Color"))
                sheetMat.SetColor("_Color", new Color(0.62f, 0.82f, 0.78f, 0.62f));
            runtimeMats.Add(sheetMat);

            var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sheet.name = "GRK11_WaterfallSheet";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(waterfallRoot.transform, false);
            sheet.transform.localPosition = Vector3.zero;
            sheet.transform.localScale = new Vector3(3.4f, 17.5f, 1f);
            var sheetMr = sheet.GetComponent<MeshRenderer>();
            sheetMr.sharedMaterial = sheetMat;
            sheetMr.shadowCastingMode = ShadowCastingMode.Off;

            var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stone.name = "GRK11_WaterfallCliff";
            Object.DestroyImmediate(stone.GetComponent<Collider>());
            stone.transform.SetParent(waterfallRoot.transform, false);
            stone.transform.localPosition = new Vector3(-0.65f, 0.55f, -3.7f);
            stone.transform.localScale = new Vector3(7.6f, 14.4f, 3.6f);
            var stoneMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.15f, 0.23f, 0.19f)
            };
            runtimeMats.Add(stoneMat);
            stone.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

            var poolMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.24f, 0.41f, 0.39f, 0.77f)
            };
            runtimeMats.Add(poolMat);
            if (poolDiscMesh == null)
                poolDiscMesh = Grk30ProceduralSilhouette.SoftDisc(0.5f, 28, 0.12f, runtimeMeshes);
            var pool = new GameObject("GRK11_WaterfallPool_GRK30");
            pool.transform.SetParent(waterfallRoot.transform, false);
            pool.transform.localPosition = new Vector3(0.4f, -7.2f, 2.2f);
            pool.transform.localScale = new Vector3(6.5f, 1f, 6.5f);
            pool.AddComponent<MeshFilter>().sharedMesh = poolDiscMesh;
            var poolMr = pool.AddComponent<MeshRenderer>();
            poolMr.sharedMaterial = poolMat;
            poolMr.shadowCastingMode = ShadowCastingMode.Off;

            var mistGo = new GameObject("GRK11_WaterfallMist");
            mistGo.transform.SetParent(waterfallRoot.transform, false);
            mistGo.transform.localPosition = new Vector3(0.2f, -5.8f, 1.6f);
            waterfallMist = mistGo.AddComponent<ParticleSystem>();
            var main = waterfallMist.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 2.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.72f, 0.86f, 0.80f, 0.22f),
                new Color(0.90f, 0.95f, 0.88f, 0.38f));
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;

            var emission = waterfallMist.emission;
            emission.rateOverTime = 40f;

            var shape = waterfallMist.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 1.6f;

            var sol = waterfallMist.colorOverLifetime;
            sol.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.78f, 0.90f, 0.84f), 0f),
                    new GradientColorKey(new Color(0.92f, 0.95f, 0.88f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.35f, 0.25f),
                    new GradientAlphaKey(0.08f, 1f)
                });
            sol.color = grad;

            var renderer = mistGo.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var mistMat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                         ?? Shader.Find("Particles/Standard Unlit")
                                         ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            ParticleSoftTextureUtil.BindSoftAdditive(mistMat);
            if (mistMat.HasProperty("_Color"))
                mistMat.SetColor("_Color", new Color(0.85f, 0.92f, 0.88f, 0.3f));
            runtimeMats.Add(mistMat);
            renderer.sharedMaterial = mistMat;

            var fillGo = new GameObject("GRK11_WaterfallFill");
            fillGo.transform.SetParent(waterfallRoot.transform, false);
            fillGo.transform.localPosition = new Vector3(0f, -2f, 1f);
            waterfallFill = fillGo.AddComponent<Light>();
            waterfallFill.type = LightType.Point;
            waterfallFill.color = new Color(0.55f, 0.78f, 0.70f);
            waterfallFill.range = 14f;
            waterfallFill.intensity = 0.55f;
            waterfallFill.shadows = LightShadows.None;
        }

        private void BuildButterflies()
        {
            butterfliesRoot = new GameObject("GRK11_RainforestButterflies");
            butterfliesRoot.transform.SetParent(root.transform, false);

            Color[] palette =
            {
                new Color(1f, 0.90f, 0.60f),
                new Color(0.50f, 0.83f, 0.90f),
            };

            for (int i = 0; i < ButterflyHomes.Length; i++)
            {
                var home = ButterflyHomes[i];
                var body = new GameObject($"GRK11_Butterfly_{i}");
                body.transform.SetParent(butterfliesRoot.transform, false);
                body.transform.position = new Vector3(home.x, 1.15f, home.y);

                // GRK-30: oval abdomen + tiny head sphere (was a lone capsule).
                if (butterflyBodyMesh == null)
                    butterflyBodyMesh = Grk30ProceduralSilhouette.OvalBody(0.5f, 0.5f, 0.5f, 10, 7, runtimeMeshes);
                var torso = new GameObject("Body_GRK30");
                torso.transform.SetParent(body.transform, false);
                torso.transform.localScale = new Vector3(0.08f, 0.06f, 0.12f);
                torso.transform.localRotation = Quaternion.identity;
                torso.AddComponent<MeshFilter>().sharedMesh = butterflyBodyMesh;
                var bodyMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = new Color(0.18f, 0.14f, 0.10f)
                };
                runtimeMats.Add(bodyMat);
                var tmr = torso.AddComponent<MeshRenderer>();
                tmr.sharedMaterial = bodyMat;
                tmr.shadowCastingMode = ShadowCastingMode.Off;
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.name = "Head_GRK30";
                Object.DestroyImmediate(head.GetComponent<Collider>());
                head.transform.SetParent(body.transform, false);
                head.transform.localPosition = new Vector3(0f, 0.01f, 0.07f);
                head.transform.localScale = new Vector3(0.045f, 0.045f, 0.05f);
                head.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
                head.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var wingMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = palette[i % palette.Length]
                };
                if (wingMat.HasProperty("_EmissionColor"))
                {
                    wingMat.EnableKeyword("_EMISSION");
                    wingMat.SetColor("_EmissionColor", palette[i % palette.Length] * 0.18f);
                }
                runtimeMats.Add(wingMat);

                var wL = GameObject.CreatePrimitive(PrimitiveType.Quad);
                wL.name = "WingL";
                Object.DestroyImmediate(wL.GetComponent<Collider>());
                wL.transform.SetParent(body.transform, false);
                wL.transform.localPosition = new Vector3(-0.08f, 0.02f, 0f);
                wL.transform.localScale = new Vector3(0.28f, 0.22f, 1f);
                wL.GetComponent<MeshRenderer>().sharedMaterial = wingMat;
                wL.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var wR = GameObject.CreatePrimitive(PrimitiveType.Quad);
                wR.name = "WingR";
                Object.DestroyImmediate(wR.GetComponent<Collider>());
                wR.transform.SetParent(body.transform, false);
                wR.transform.localPosition = new Vector3(0.08f, 0.02f, 0f);
                wR.transform.localScale = new Vector3(0.28f, 0.22f, 1f);
                wR.GetComponent<MeshRenderer>().sharedMaterial = wingMat;
                wR.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                butterflyBodies.Add(body.transform);
                butterflyWingL.Add(wL.transform);
                butterflyWingR.Add(wR.transform);
            }
            hasGrk30LifeSilhouette = ButterflyCount > 0;
        }

        private void BuildCanopyEdgeFireflies()
        {
            var go = new GameObject("GRK11_CanopyEdgeFireflies");
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(0f, 4.5f, -22f);

            canopyEdgeFireflies = go.AddComponent<ParticleSystem>();
            var main = canopyEdgeFireflies.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(0.78f, 1f, 0.35f, 0.85f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            var emission = canopyEdgeFireflies.emission;
            emission.rateOverTime = 0f;

            var shape = canopyEdgeFireflies.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 6f, 18f);

            var col = canopyEdgeFireflies.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.85f, 1f, 0.42f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.95f, 0.25f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var mat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                     ?? Shader.Find("Particles/Standard Unlit")
                                     ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            ParticleSoftTextureUtil.BindSoftAdditive(mat);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", new Color(0.85f, 1f, 0.4f, 1f));
            runtimeMats.Add(mat);
            renderer.sharedMaterial = mat;
        }

        private void StepGodRays(float dt)
        {
            if (shaftsGroup == null) return;
            float pulse = 0.92f + 0.08f * Mathf.Sin(clock * 0.23f);
            float strength = godRayStrength * pulse;
            for (int i = 0; i < runtimeMats.Count; i++)
            {
                var m = runtimeMats[i];
                if (m != null && m.HasProperty("_Strength") && m.shader != null &&
                    m.shader.name.IndexOf("GodRay", System.StringComparison.Ordinal) >= 0)
                {
                    m.SetFloat("_Strength", 0.22f * strength);
                }
            }
            for (int i = 0; i < shaftSpots.Count; i++)
            {
                if (shaftSpots[i] != null)
                    shaftSpots[i].intensity = (2.8f + (i % 3) * 0.45f) * strength;
            }
            shaftsGroup.SetActive(strength > 0.05f);
        }

        private void StepWaterfall(float dt)
        {
            if (waterfallRoot == null) return;
            var sheet = waterfallRoot.transform.Find("GRK11_WaterfallSheet");
            if (sheet != null)
            {
                float wobble = 1f + 0.012f * Mathf.Sin(clock * 2.85f);
                sheet.localScale = new Vector3(3.4f * wobble, 17.5f, 1f);
                sheet.localPosition = new Vector3(0.05f * Mathf.Sin(clock * 1.7f), 0f, 0f);
            }
            if (waterfallFill != null)
                waterfallFill.intensity = Mathf.Lerp(0.55f, 0.18f, dayNight);
            if (waterfallMist != null)
            {
                var emission = waterfallMist.emission;
                emission.rateOverTime = Mathf.Lerp(22f, 10f, dayNight);
            }
        }

        private void StepButterflies(float dt)
        {
            for (int i = 0; i < butterflyBodies.Count; i++)
            {
                var body = butterflyBodies[i];
                if (body == null) continue;
                Vector2 home = ButterflyHomes[i % ButterflyHomes.Length];
                float t = clock * (0.52f + i * 0.05f) + i * 3.4f;
                float bx = home.x + 1.15f * Mathf.Sin(t * 0.70f) + 0.32f * Mathf.Cos(t * 1.6f);
                float bz = home.y + 1.05f * Mathf.Cos(t * 0.56f) + 0.28f * Mathf.Sin(t * 1.3f);
                if (bz > -9f && bz < 4f)
                {
                    if (bx > -5.4f && bx < 0f) bx = -5.4f;
                    if (bx < 5.4f && bx >= 0f) bx = 5.4f;
                }
                float by = 0.95f + 0.28f * Mathf.Sin(t * 1.85f + i) + 0.12f * Mathf.Cos(t * 3.0f);
                by = Mathf.Lerp(by, by * 0.7f + 0.4f, dayNight * 0.35f);
                body.position = new Vector3(bx, by, bz);
                float yaw = Mathf.Atan2(
                    1.15f * 0.70f * Mathf.Cos(t * 0.70f),
                    -1.05f * 0.56f * Mathf.Sin(t * 0.56f)) * Mathf.Rad2Deg;
                body.rotation = Quaternion.Euler(0f, yaw, 0f);

                float flap = 0.22f + Mathf.Sin(clock * (11.2f + i * 0.8f) + i * 2.1f) * 0.90f;
                if (butterflyWingL[i] != null)
                    butterflyWingL[i].localRotation = Quaternion.Euler(0f, 0f, -flap * 42f);
                if (butterflyWingR[i] != null)
                    butterflyWingR[i].localRotation = Quaternion.Euler(0f, 0f, flap * 42f);
            }
            if (butterfliesRoot != null)
                butterfliesRoot.SetActive(dayNight < 0.92f);
        }

        private void StepCanopyEdgeFireflies(float dt)
        {
            if (canopyEdgeFireflies == null) return;
            var emission = canopyEdgeFireflies.emission;
            float rate = fireflyRead > 0.01f ? Mathf.Lerp(0f, 48f, fireflyRead) : 0f;
            emission.rateOverTime = rate;
            if (fireflyRead > 0.01f)
            {
                if (!canopyEdgeFireflies.isPlaying) canopyEdgeFireflies.Play(true);
            }
            else if (canopyEdgeFireflies.isPlaying)
            {
                canopyEdgeFireflies.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static void SetPsPaused(ParticleSystem ps, bool paused)
        {
            if (ps == null) return;
            var emission = ps.emission;
            if (paused)
            {
                emission.enabled = false;
                ps.Pause(true);
            }
            else
            {
                emission.enabled = true;
                if (!ps.isPlaying) ps.Play(true);
            }
        }

        private static Mesh BuildOpenCylinderMesh(float topRadius, float bottomRadius, float height, int segments)
        {
            segments = Mathf.Max(8, segments);
            var mesh = new Mesh { name = "GRK11_GodRayCylinder" };
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts[i] = new Vector3(c * topRadius, height * 0.5f, s * topRadius);
                verts[i + segments + 1] = new Vector3(c * bottomRadius, -height * 0.5f, s * bottomRadius);
                var n = new Vector3(c, 0f, s).normalized;
                normals[i] = n;
                normals[i + segments + 1] = n;
                uvs[i] = new Vector2(u, 1f);
                uvs[i + segments + 1] = new Vector2(u, 0f);
            }
            var tris = new int[segments * 6];
            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int top0 = i;
                int top1 = i + 1;
                int bot0 = i + segments + 1;
                int bot1 = i + segments + 2;
                tris[ti++] = top0; tris[ti++] = bot0; tris[ti++] = top1;
                tris[ti++] = top1; tris[ti++] = bot0; tris[ti++] = bot1;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void TeardownVisuals()
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
                root = null;
            }
            shaftsGroup = null;
            waterfallRoot = null;
            butterfliesRoot = null;
            waterfallMist = null;
            canopyEdgeFireflies = null;
            waterfallFill = null;
            butterflyBodies.Clear();
            butterflyWingL.Clear();
            butterflyWingR.Clear();
            shaftSpots.Clear();
            GodRayCount = 0;

            for (int i = 0; i < runtimeMats.Count; i++)
                if (runtimeMats[i] != null) Object.DestroyImmediate(runtimeMats[i]);
            runtimeMats.Clear();
            for (int i = 0; i < runtimeMeshes.Count; i++)
                if (runtimeMeshes[i] != null) Object.DestroyImmediate(runtimeMeshes[i]);
            runtimeMeshes.Clear();
            butterflyBodyMesh = null;
            poolDiscMesh = null;
            hasGrk30LifeSilhouette = false;
            built = false;
        }
    }
}
