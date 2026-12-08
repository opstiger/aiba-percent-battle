using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-03 · 1:1 progressive evolution for rainforest / christmasEve / lunarCrater / beachSunset.
    /// Web: config.js SCENE_PRESETS.*.progression + rainforest.js updateCycle / hoop fireflies +
    /// christmas-court.js day→night + world-wonders.js lunarEclipse + environments.js updateBeachSunset.
    /// Wired by Grok into VenuePresetManager for Rainforest/ChristmasEve/LunarCrater/BeachSunset only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProgressiveVenuesEvolutionController : MonoBehaviour
    {
        public const int ForestFireflyMobile = 360;
        public const int HoopFireflyMobile = 120;
        public const int SnowFlakeCount = 420;
        public const int CrystalProxyCount = 12;

        // rainforest.js updateCycle
        // 0.00..0.22 Afternoon → 0.22..0.44 Dusk → 0.44..0.56 Pitch-Black → 0.52..1.00 Firefly Night
        public static readonly (float Cut, string Name)[] RainforestStages =
        {
            (0.52f, "fireflyNight"),
            (0.44f, "pitchBlack"),
            (0.22f, "sunsetDusk"),
            (0.00f, "afternoonSun"),
        };

        // christmas-court.js dataset.environmentPhase
        public static readonly (float Cut, string Name)[] ChristmasStages =
        {
            (0.68f, "christmasNight"),
            (0.28f, "christmasBlueHour"),
            (0.00f, "christmasDusk"),
        };

        // world-wonders.js lunar stage
        public static readonly (float Cut, string Name)[] LunarStages =
        {
            (0.65f, "redEclipse"), // eclipseAmount threshold (not raw p)
            (0.38f, "landerDescent"),
            (0.18f, "baseAwakening"),
            (0.00f, "apolloDay"),
        };

        // environments.js updateBeachSunset dataset.environmentPhase
        public static readonly (float Cut, string Name)[] BeachStages =
        {
            (0.75f, "night"),
            (0.50f, "dusk"),
            (0.25f, "sunset"),
            (0.00f, "golden"),
        };

        static readonly Color DaySun = Hex(0xffe1b0);
        static readonly Color DuskSun = Hex(0xff6b2c);
        static readonly Color NightSun = Hex(0x3a5882);
        static readonly Color DayAmb = Hex(0x9fb8a8);
        static readonly Color DuskAmb = Hex(0x88544c);
        static readonly Color NightAmb = Hex(0x0b1622);
        static readonly Color DayFog = Hex(0x4b6356);
        static readonly Color DuskFog = Hex(0x52312a);
        static readonly Color NightFog = Hex(0x03070c);
        static readonly Color FireflyFog = Hex(0x07120c);

        static readonly Color LunarDaySun = Hex(0xfff8ee);
        static readonly Color LunarEclSun = Hex(0xd84624);
        static readonly Color LunarDayAmb = Hex(0x8a909a);
        static readonly Color LunarEclAmb = Hex(0x421614);
        static readonly Color LunarDayFog = Hex(0x030408);
        static readonly Color LunarEclFog = Hex(0x160506);

        static readonly Color[] BeachSkyStops =
        {
            Hex(0xf1a05f), Hex(0xb86792), Hex(0x39466f), Hex(0x07111f)
        };
        static readonly Color OceanStart = Hex(0x447c94);
        static readonly Color OceanNight = Hex(0x102938);
        static readonly Color SunDiscStart = Hex(0xffd477);
        static readonly Color SunDiscEnd = Hex(0xd75d3c);
        static readonly Color SunLightStart = Hex(0xffd5a0);
        static readonly Color SunLightEnd = Hex(0x7d91bc);
        static readonly Color HemiNight = Hex(0xb6d6ff);

        // christmas-court.js lightPhases[0..2] colors + levels
        static readonly Color[][] XmasFogTopHorizonWarmKeyFill =
        {
            new[] { Hex(0x9196a9), Hex(0x364967), Hex(0xb49aa3), Hex(0xffd0a0), Hex(0xffbb7c), Hex(0xbacde7) },
            new[] { Hex(0x637e9d), Hex(0x1b315a), Hex(0x7a8cae), Hex(0x929acd), Hex(0xadd1ff), Hex(0x819ecb) },
            new[] { Hex(0x344a69), Hex(0x081426), Hex(0x344e76), Hex(0x596e99), Hex(0x95beff), Hex(0x7e9bc7) },
        };
        static readonly float[][] XmasLevels =
        {
            new[] { 1.15f, 0.65f, 0.27f },
            new[] { 0.68f, 0.60f, 0.23f },
            new[] { 0.38f, 0.46f, 0.20f },
        };
        static readonly Color StormTint = Hex(0x7390af);

        VenuePresetKind venueKind;
        GameObject venueRoot;
        Transform fxRoot;
        Light keyLight;
        Light fillLight;
        Light hoopFireflyLight;
        ParticleSystem forestFirefliesPs;
        ParticleSystem hoopFirefliesPs;
        ParticleSystem snowPs;
        MeshRenderer sunDiscRenderer;
        MeshRenderer oceanRenderer;
        MeshRenderer earthProxyRenderer;
        MeshRenderer landerProxyRenderer;
        MeshRenderer[] crystalRenderers;
        Light[] lampLights;
        Light treeFillLight;
        Light windowLight;
        Mesh crystalMesh;
        List<Material> ownedMats = new List<Material>();

        float targetProgress;
        float progress;
        float progressVel;
        float clock;
        float christmasDay; // also driven by shot progress (1:1 levels via night=smooth(day,.20,.89))
        float previousProgress;
        float rippleEnergy;
        float missionTime = -1f;
        int makesProxy;
        bool paused;
        bool bound;
        TrainingGymRackRushDriver cachedDriver;
        string stageName = "idle";

        public VenuePresetKind Venue => venueKind;
        public float Progress => progress;
        public float TargetProgress => targetProgress;
        public string Stage => stageName;
        public float Dusk { get; private set; }
        public float Night { get; private set; }
        public float DarkPitch { get; private set; }
        public float Firefly { get; private set; }
        public float EclipseAmount { get; private set; }
        public float CrystalPower { get; private set; }
        public float ChristmasNight { get; private set; }
        public float BeachLamp { get; private set; }
        public float RippleEnergy => rippleEnergy;

        public void AttachToVenue(VenuePresetKind venue, GameObject root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (venue != VenuePresetKind.Rainforest
                && venue != VenuePresetKind.ChristmasEve
                && venue != VenuePresetKind.LunarCrater
                && venue != VenuePresetKind.BeachSunset)
            {
                throw new ArgumentException("GRK-03 only supports Rainforest / ChristmasEve / LunarCrater / BeachSunset", nameof(venue));
            }

            TearDownFx();
            venueKind = venue;
            venueRoot = root;
            bound = true;
            paused = false;
            cachedDriver = null;
            ResetStateOnly();

            var fxGo = new GameObject("GRK03_ProgressiveFx");
            fxGo.transform.SetParent(root.transform, false);
            fxRoot = fxGo.transform;

            EnsureLights();
            switch (venue)
            {
                case VenuePresetKind.Rainforest: BuildRainforestFx(); break;
                case VenuePresetKind.ChristmasEve: BuildChristmasFx(); break;
                case VenuePresetKind.LunarCrater: BuildLunarFx(); break;
                case VenuePresetKind.BeachSunset: BuildBeachFx(); break;
            }

            ApplyVisuals(0f, force: true);
        }

        public void SetShotProgress(float progress01, int actualMakes = -1)
        {
            targetProgress = Mathf.Clamp01(progress01);
            // Proxy "makes" for lunar lander gate (web: p>=.24 || makes>=3)
            makesProxy = actualMakes >= 0 ? actualMakes : Mathf.Max(makesProxy, Mathf.RoundToInt(targetProgress * 24f));
            if (venueKind == VenuePresetKind.ChristmasEve)
                christmasDay = Mathf.Max(christmasDay, targetProgress);
        }

        public void SetPaused(bool value) => paused = value;

        public void ResetOnSwitch()
        {
            ResetStateOnly();
            ApplyVisuals(0f, force: true);
            if (forestFirefliesPs != null) forestFirefliesPs.Clear(true);
            if (hoopFirefliesPs != null) hoopFirefliesPs.Clear(true);
            if (snowPs != null) snowPs.Clear(true);
        }

        public void SnapToProgress()
        {
            progress = targetProgress;
            progressVel = 0f;
            if (venueKind == VenuePresetKind.ChristmasEve)
                christmasDay = targetProgress;
            ApplyVisuals(0f, force: true);
        }

        public void StepTime(float dt)
        {
            if (!bound || paused || dt <= 0f) return;
            clock += dt;

            // rainforest.js / world-wonders.js smoothDamp (non-battle): smoothTime=2.0, maxSpeed=0.15
            progress = SmoothDamp(progress, targetProgress, ref progressVel, 2.0f, 0.15f, dt);

            if (venueKind == VenuePresetKind.ChristmasEve)
            {
                // christmas-court.js: c.day = min(1, c.day+dt/62) during playable; shot progress also lifts day
                christmasDay = Mathf.Min(1f, Mathf.Max(christmasDay + dt / 62f, targetProgress));
            }

            if (venueKind == VenuePresetKind.LunarCrater)
            {
                // world-wonders.js: mission starts at p>=.24 || makes>=3
                if (missionTime < 0f && (progress >= 0.24f || makesProxy >= 3))
                    missionTime = 0f;
                if (missionTime >= 0f) missionTime += dt;
            }

            // Hoop ink-ripple proxy: progress jump ≈ made shot near hoop
            if (progress > previousProgress + 0.008f)
                rippleEnergy = Mathf.Min(1.45f, rippleEnergy + (progress - previousProgress) * 6.5f);
            previousProgress = progress;
            rippleEnergy = Mathf.Max(0f, rippleEnergy - dt * 0.55f);

            ApplyVisuals(dt, force: false);
        }

        void Update()
        {
            if (!bound || !Application.isPlaying) return;

            // PIT-02: pause from gameplay/menu flags — never Time.timeScale == 0
            if (cachedDriver == null)
                cachedDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            paused = cachedDriver != null && (cachedDriver.IsGameplayPaused || cachedDriver.IsInMenu);

            StepTime(Time.deltaTime);
        }

        void OnDestroy() => TearDownFx();

        void ResetStateOnly()
        {
            targetProgress = 0f;
            progress = 0f;
            progressVel = 0f;
            clock = 0f;
            christmasDay = 0f;
            previousProgress = 0f;
            rippleEnergy = 0f;
            missionTime = -1f;
            makesProxy = 0;
            Dusk = Night = DarkPitch = Firefly = 0f;
            EclipseAmount = CrystalPower = 0f;
            ChristmasNight = BeachLamp = 0f;
            stageName = StageAt(0f, 0f);
        }

        void EnsureLights()
        {
            keyLight = FindOrCreateLight("GRK03_Key", LightType.Directional, new Vector3(28f, -35f, 0f), Color.white, 1.2f);
            fillLight = FindOrCreateLight("GRK03_Fill", LightType.Directional, new Vector3(55f, 140f, 0f), new Color(0.55f, 0.65f, 0.78f), 0.35f);
        }

        Light FindOrCreateLight(string name, LightType type, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        void BuildRainforestFx()
        {
            forestFirefliesPs = BuildFireflyPs("ForestFireflies", ForestFireflyMobile, new Color(0.78f, 1f, 0.35f), 0.09f);
            SeedForestFireflies(forestFirefliesPs, ForestFireflyMobile);
            hoopFirefliesPs = BuildFireflyPs("HoopFireflies", HoopFireflyMobile, new Color(0.85f, 1f, 0.42f), 0.07f);
            SeedHoopFireflies(hoopFirefliesPs, HoopFireflyMobile);

            var hl = new GameObject("HoopFireflyLight");
            hl.transform.SetParent(fxRoot, false);
            hl.transform.position = TrainingGymConfig.HoopCenter + new Vector3(0f, 0.15f, 0f);
            hoopFireflyLight = hl.AddComponent<Light>();
            hoopFireflyLight.type = LightType.Point;
            hoopFireflyLight.color = Hex(0xc8ff54);
            hoopFireflyLight.range = 6.5f;
            hoopFireflyLight.intensity = 0f;
        }

        void BuildChristmasFx()
        {
            snowPs = BuildSnowPs("ChristmasSnow", SnowFlakeCount);
            treeFillLight = FindOrCreatePoint("TreeFill", new Vector3(0f, 4.2f, -4f), Hex(0xffb070), 3.6f, 12f);
            windowLight = FindOrCreatePoint("WindowWarm", new Vector3(-6.5f, 3.2f, -2f), Hex(0xffc090), 4.5f, 10f);
            lampLights = new[]
            {
                FindOrCreatePoint("LampL", new Vector3(-8.5f, 3.8f, 2f), Hex(0xffd0a0), 10f, 14f),
                FindOrCreatePoint("LampR", new Vector3(8.5f, 3.8f, 2f), Hex(0xffd0a0), 10f, 14f),
            };
        }

        void BuildLunarFx()
        {
            // Earth covering sun proxy + lander descent + crystal clusters glow
            earthProxyRenderer = MakeSphere("EarthProxy", new Vector3(16.5f, 18.5f, -74f), 4.2f, Hex(0x3a6ab5), Hex(0xd84624), 0.2f);
            landerProxyRenderer = MakeBox("SupplyLanderProxy", new Vector3(-6.5f, 3.2f + 36f, -14f), new Vector3(1.4f, 1.1f, 1.4f), Hex(0xb8b2a8), Hex(0xffaa55), 0.05f);
            landerProxyRenderer.enabled = false;

            crystalRenderers = new MeshRenderer[CrystalProxyCount];
            var crystalCols = new[] { Hex(0x7ad7ff), Hex(0xc9a0ff), Hex(0x9cffc8), Hex(0xffe08a) };
            for (int i = 0; i < CrystalProxyCount; i++)
            {
                float ang = i * 0.9f;
                var pos = new Vector3(Mathf.Cos(ang) * (4.5f + (i % 3)), 0.35f + (i % 4) * 0.12f, TrainingGymConfig.HoopCenter.z + 2.5f + Mathf.Sin(ang) * 3.2f);
                crystalRenderers[i] = MakeCrystal($"Crystal_{i}", pos, crystalCols[i % crystalCols.Length]);
            }
        }

        void BuildBeachFx()
        {
            sunDiscRenderer = MakeSphere("SunDisc", new Vector3(-18f, 8.5f, -48f), 2.8f, SunDiscStart, SunDiscStart, 0.8f);
            oceanRenderer = MakePlane("OceanProxy", new Vector3(0f, -0.16f, -39f), new Vector2(100f, 36f), OceanStart);

            lampLights = new Light[2];
            lampLights[0] = FindOrCreatePoint("BeachLampL", new Vector3(-9.15f + 0.63f, 3.92f, 5f), Hex(0xffb45d), 0f, 14f);
            lampLights[1] = FindOrCreatePoint("BeachLampR", new Vector3(9.15f - 0.63f, 3.92f, 5f), Hex(0xffb45d), 0f, 14f);
        }

        Light FindOrCreatePoint(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        ParticleSystem BuildFireflyPs(string name, int count, Color tint, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 8f;
            main.startSize = size;
            main.startColor = tint;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0.15f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0.2f, 1f) });
            col.color = grad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewUnlitParticles(tint);
            return ps;
        }

        void SeedForestFireflies(ParticleSystem ps, int count)
        {
            var particles = new ParticleSystem.Particle[count];
            var rng = new System.Random(20261206);
            for (int i = 0; i < count; i++)
            {
                bool nearCourt = i % 3 != 0;
                float x = (float)(rng.NextDouble() - 0.5) * (nearCourt ? 22f : 52f);
                float y = nearCourt
                    ? 0.35f + Mathf.Pow((float)rng.NextDouble(), 1.25f) * 5.8f
                    : 0.55f + Mathf.Pow((float)rng.NextDouble(), 1.15f) * 11.5f;
                float z = nearCourt ? -16f + (float)rng.NextDouble() * 28f : -46f + (float)rng.NextDouble() * 66f;
                float wake = i < count * 0.08f
                    ? (float)rng.NextDouble() * 0.18f
                    : 0.16f + Mathf.Pow((float)rng.NextDouble(), 0.85f) * 0.84f;
                particles[i].position = new Vector3(x, y, z);
                particles[i].startSize = 0.06f + (float)rng.NextDouble() * 0.08f;
                particles[i].startColor = Color.Lerp(new Color(0.72f, 1f, 0.28f), new Color(1f, 0.92f, 0.35f), (float)rng.NextDouble());
                particles[i].remainingLifetime = 999f;
                particles[i].startLifetime = 999f;
                // encode wake threshold in angularVelocity for ApplyVisuals
                particles[i].angularVelocity = wake;
                particles[i].velocity = Vector3.zero;
            }
            ps.SetParticles(particles, count);
        }

        void SeedHoopFireflies(ParticleSystem ps, int count)
        {
            var particles = new ParticleSystem.Particle[count];
            var rng = new System.Random(20261207);
            Vector3 hoop = TrainingGymConfig.HoopCenter + new Vector3(0f, 0.15f, 0f);
            for (int i = 0; i < count; i++)
            {
                bool inRimHalo = i < count * 0.58f;
                float rad = inRimHalo
                    ? 0.32f + Mathf.Pow((float)rng.NextDouble(), 1.25f) * 1.75f
                    : 1.6f + (float)rng.NextDouble() * 3.0f;
                float theta = (float)rng.NextDouble() * Mathf.PI * 2f;
                float elev = ((float)rng.NextDouble() - 0.42f) * (inRimHalo ? 1.55f : 2.4f);
                float wake = i < count * 0.10f
                    ? (float)rng.NextDouble() * 0.16f
                    : 0.14f + Mathf.Pow((float)rng.NextDouble(), 0.85f) * 0.86f;
                var pos = new Vector3(
                    hoop.x + Mathf.Cos(theta) * rad,
                    Mathf.Max(0.55f, hoop.y + elev),
                    hoop.z + Mathf.Sin(theta) * rad * 0.85f);
                particles[i].position = pos;
                particles[i].startSize = 0.05f + (float)rng.NextDouble() * 0.07f;
                particles[i].startColor = new Color(0.80f, 1f, 0.40f, 0f);
                particles[i].remainingLifetime = 999f;
                particles[i].startLifetime = 999f;
                particles[i].angularVelocity = wake;
                particles[i].velocity = Vector3.zero;
            }
            ps.SetParticles(particles, count);
        }

        ParticleSystem BuildSnowPs(string name, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 6.5f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.92f, 0.95f, 1f, 0.85f);
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.05f;
            main.startSpeed = 0.4f;
            var emission = ps.emission;
            emission.rateOverTime = 40f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 1f, 36f);
            go.transform.position = new Vector3(0f, 12f, -2f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewUnlitParticles(Color.white);
            ps.Play();
            return ps;
        }

        MeshRenderer MakeSphere(string name, Vector3 pos, float radius, Color albedo, Color emission, float emissionIntensity)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(fxRoot, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (radius * 2f);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = NewLit(albedo, emission, emissionIntensity);
            return mr;
        }

        MeshRenderer MakeBox(string name, Vector3 pos, Vector3 scale, Color albedo, Color emission, float emissionIntensity)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(fxRoot, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = NewLit(albedo, emission, emissionIntensity);
            return mr;
        }

        MeshRenderer MakePlane(string name, Vector3 pos, Vector2 size, Color albedo)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(fxRoot, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = NewLit(albedo, Color.black, 0f);
            return mr;
        }

        MeshRenderer MakeCrystal(string name, Vector3 pos, Color tint)
        {
            // GRK-30: octahedron silhouette (was PrimitiveType.Capsule stub).
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.32f, 0.72f, 0.32f);
            go.transform.rotation = Quaternion.Euler(12f, pos.x * 40f, -8f);
            if (crystalMesh == null)
                crystalMesh = Grk30ProceduralSilhouette.Octahedron(0.5f);
            go.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = NewLit(tint * 0.35f, tint, 0.18f);
            return mr;
        }

        Material NewLit(Color albedo, Color emission, float emissionIntensity)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission * emissionIntensity);
            }
            ownedMats.Add(mat);
            return mat;
        }

        Material NewUnlitParticles(Color tint)
        {
            var shader = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            ParticleSoftTextureUtil.BindSoftAdditive(mat);
            mat.color = tint;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            ownedMats.Add(mat);
            return mat;
        }

        void ApplyVisuals(float dt, bool force)
        {
            switch (venueKind)
            {
                case VenuePresetKind.Rainforest: ApplyRainforest(dt); break;
                case VenuePresetKind.ChristmasEve: ApplyChristmas(dt); break;
                case VenuePresetKind.LunarCrater: ApplyLunar(dt); break;
                case VenuePresetKind.BeachSunset: ApplyBeach(dt); break;
            }
            stageName = StageAt(progress, EclipseAmount);
            _ = force;
        }

        void ApplyRainforest(float dt)
        {
            float p = progress;
            // rainforest.js updateCycle
            Dusk = Smoothstep(p, 0.14f, 0.34f) * (1f - Smoothstep(p, 0.40f, 0.52f));
            Night = Smoothstep(p, 0.38f, 0.50f);
            DarkPitch = Smoothstep(p, 0.45f, 0.53f) * (1f - Smoothstep(p, 0.64f, 0.84f) * 0.35f);
            Firefly = Smoothstep(p, 0.52f, 0.80f);

            float sunElev = Mathf.Lerp(0.255f, 0.095f, Smoothstep(p, 0.14f, 0.46f));
            var sunDir = new Vector3(
                Mathf.Lerp(-0.33f, -0.52f, Dusk),
                Mathf.Lerp(sunElev, 0.42f, Night),
                Mathf.Lerp(-0.91f, -0.78f, Dusk)).normalized;
            if (keyLight != null)
            {
                keyLight.transform.rotation = Quaternion.LookRotation(-sunDir);
                keyLight.color = Color.Lerp(Color.Lerp(DaySun, DuskSun, Dusk), NightSun, Night);
                keyLight.intensity = Mathf.Lerp(Mathf.Lerp(1.52f, 1.08f, Dusk), 0.07f + 0.04f * Firefly, Night);
            }
            if (fillLight != null)
            {
                fillLight.color = Color.Lerp(Color.Lerp(DayAmb, DuskAmb, Dusk), NightAmb, Night);
                fillLight.intensity = Mathf.Lerp(Mathf.Lerp(0.42f, 0.28f, Dusk), 0.055f + 0.035f * Firefly, Night);
            }

            var fog = Color.Lerp(Color.Lerp(DayFog, DuskFog, Dusk), NightFog, Night);
            fog = Color.Lerp(fog, FireflyFog, Firefly * 0.45f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = Mathf.Lerp(28f, 16f, Night);
            RenderSettings.fogEndDistance = Mathf.Lerp(155f, 92f, Night);
            RenderSettings.ambientLight = Color.Lerp(Color.Lerp(DayAmb, DuskAmb, Dusk), NightAmb, Night);
            if (Camera.main != null) Camera.main.backgroundColor = fog;

            UpdateFireflyParticles(forestFirefliesPs, Firefly, dt, forestDrift: true);
            UpdateFireflyParticles(hoopFirefliesPs, Firefly, dt, forestDrift: false);
            if (hoopFireflyLight != null)
                hoopFireflyLight.intensity = Firefly * ((1.15f + 0.25f * Mathf.Sin(clock * 2.1f)) + rippleEnergy * 0.35f);
        }

        void UpdateFireflyParticles(ParticleSystem ps, float ffAmount, float dt, bool forestDrift)
        {
            if (ps == null) return;
            int max = ps.main.maxParticles;
            var particles = new ParticleSystem.Particle[max];
            int n = ps.GetParticles(particles);
            for (int i = 0; i < n; i++)
            {
                float wakeTh = particles[i].angularVelocity;
                float wake = Smoothstep(ffAmount, wakeTh * 0.78f, Mathf.Min(1f, wakeTh * 0.78f + 0.22f));
                if (forestDrift)
                    wake = Smoothstep(ffAmount, wakeTh * 0.82f, Mathf.Min(1f, wakeTh * 0.82f + 0.22f));

                float ph = i * 0.173f;
                float t = clock * (0.34f + 0.26f * Frac(ph * 3.17f)) + ph * 9.7f;
                Vector3 drift = forestDrift
                    ? new Vector3(
                        Mathf.Sin(t * 0.71f + ph) * 0.95f + Mathf.Cos(t * 1.37f - ph * 2.1f) * 0.42f,
                        Mathf.Sin(t * 0.89f + ph * 1.7f) * 0.52f + Mathf.Cos(t * 0.43f + ph) * 0.28f,
                        Mathf.Cos(t * 0.63f - ph * 1.3f) * 0.95f + Mathf.Sin(t * 1.21f + ph) * 0.40f) * dt * 0.35f
                    : new Vector3(
                        Mathf.Sin(t * 0.82f) * 0.26f + Mathf.Cos(t * 1.43f + ph) * 0.10f,
                        Mathf.Sin(t * 1.05f + ph) * 0.18f + Mathf.Cos(t * 0.57f) * 0.09f,
                        Mathf.Cos(t * 0.74f - ph) * 0.24f + Mathf.Sin(t * 1.29f) * 0.10f) * dt * 0.55f;

                // Ink-in-water scatter near hoop when rippleEnergy > 0
                if (!forestDrift && rippleEnergy > 0.01f)
                {
                    Vector3 hoop = TrainingGymConfig.HoopCenter;
                    Vector3 d = particles[i].position - hoop;
                    float dist = d.magnitude + 1e-4f;
                    float fall = Mathf.Exp(-dist * 0.55f);
                    Vector3 push = d / dist * (rippleEnergy * fall * 1.8f * dt);
                    // tangential curl
                    Vector3 swirl = Vector3.Cross(Vector3.up, d).normalized * (rippleEnergy * fall * 1.1f * dt);
                    particles[i].position += push + swirl;
                }
                else
                {
                    particles[i].position += drift;
                }

                float blinkWave = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(clock * (1.35f + Frac(ph * 5.3f) * 1.45f) + ph * 13f) * 0.5f + 0.5f), 1.75f);
                float pulse = 0.22f + 0.78f * blinkWave;
                var c = particles[i].startColor;
                c.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(wake * pulse) * 255f);
                particles[i].startColor = c;
                particles[i].remainingLifetime = 999f;
            }
            ps.SetParticles(particles, n);
            if (ffAmount > 0.01f && !ps.isPlaying) ps.Play();
            if (ffAmount <= 0.01f && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void ApplyChristmas(float dt)
        {
            float day = christmasDay;
            ChristmasNight = Smoothstep(day, 0.20f, 0.89f);
            bool blue = day < 0.47f;
            float phase = Smoothstep(day, blue ? 0f : 0.47f, blue ? 0.47f : 1f);
            int startIdx = blue ? 0 : 1;
            int endIdx = blue ? 1 : 2;
            var startC = XmasFogTopHorizonWarmKeyFill[startIdx];
            var endC = XmasFogTopHorizonWarmKeyFill[endIdx];
            var startL = XmasLevels[startIdx];
            var endL = XmasLevels[endIdx];

            // front snow gust cycle ~67s (visual intensity only)
            float cycle = clock % 67f;
            float front = Smoothstep(cycle, 8f, 23f) * (1f - Smoothstep(cycle, 34f, 50f));
            float breath = (0.5f + 0.5f * Mathf.Sin(clock * 0.73f + 0.28f * Mathf.Sin(clock * 0.41f)))
                           * (0.5f + 0.5f * Mathf.Sin(clock * 0.28f + 1.6f));
            float gust = Mathf.Clamp01(0.09f + 0.20f * breath + front * (0.43f + 0.51f * breath));
            float snowRate = Mathf.Clamp01(0.21f + front * 0.70f + breath * 0.11f);

            Color fog = Color.Lerp(startC[0], endC[0], phase);
            Color top = Color.Lerp(startC[1], endC[1], phase);
            Color horizon = Color.Lerp(startC[2], endC[2], phase);
            Color key = Color.Lerp(startC[4], endC[4], phase);
            Color fill = Color.Lerp(startC[5], endC[5], phase);
            fog = Color.Lerp(fog, StormTint, front * 0.27f);
            top = Color.Lerp(top, StormTint, front * 0.34f);

            float keyLevel = Mathf.Lerp(startL[0], endL[0], phase);
            float fillLevel = Mathf.Lerp(startL[1], endL[1], phase);
            float ambientLevel = Mathf.Lerp(startL[2], endL[2], phase);

            if (keyLight != null)
            {
                keyLight.color = key;
                keyLight.intensity = keyLevel * (1f - front * 0.59f);
                keyLight.transform.position = new Vector3(
                    Mathf.Lerp(-17f, -7f, ChristmasNight),
                    Mathf.Lerp(10f, 19f, ChristmasNight),
                    Mathf.Lerp(6f, -10f, ChristmasNight));
                keyLight.transform.rotation = Quaternion.LookRotation(-keyLight.transform.position.normalized);
            }
            if (fillLight != null)
            {
                fillLight.color = fill;
                fillLight.intensity = fillLevel * (1f - front * 0.21f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = Mathf.Lerp(16f, 7f, front);
            RenderSettings.fogEndDistance = Mathf.Lerp(119f, 90f, ChristmasNight) - front * 40f;
            RenderSettings.ambientLight = Color.Lerp(horizon, top, 0.35f) * ambientLevel;
            if (Camera.main != null) Camera.main.backgroundColor = top;

            float night = ChristmasNight;
            if (windowLight != null) windowLight.intensity = Mathf.Lerp(4.5f, 12f, night) + front * 1.5f;
            if (treeFillLight != null) treeFillLight.intensity = Mathf.Lerp(3.6f, 10f, night) + front * 1.6f;
            if (lampLights != null)
            {
                foreach (var lamp in lampLights)
                {
                    if (lamp == null) continue;
                    lamp.intensity = Mathf.Lerp(10f, 29f, night) + front * 10f;
                }
            }
            if (snowPs != null)
            {
                var emission = snowPs.emission;
                emission.rateOverTime = 18f + snowRate * 90f + gust * 40f;
                var main = snowPs.main;
                main.startColor = Color.Lerp(new Color(0.92f, 0.95f, 1f, 0.75f), new Color(0.78f, 0.86f, 1f, 0.95f), night);
                if (!snowPs.isPlaying) snowPs.Play();
            }
            _ = dt;
        }

        void ApplyLunar(float dt)
        {
            float p = progress;
            EclipseAmount = Smoothstep(p, 0.42f, 0.74f);
            CrystalPower = 0.18f + Smoothstep(p, 0.12f, 0.82f) * 0.90f;

            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(LunarDaySun, LunarEclSun, EclipseAmount);
                keyLight.intensity = Mathf.Lerp(1.52f, 0.56f, EclipseAmount);
                keyLight.transform.rotation = Quaternion.Euler(38f - EclipseAmount * 12f, -25f, 0f);
            }
            if (fillLight != null)
            {
                fillLight.color = Color.Lerp(LunarDayAmb, LunarEclAmb, EclipseAmount);
                fillLight.intensity = Mathf.Lerp(0.28f, 0.22f, EclipseAmount);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(LunarDayFog, LunarEclFog, EclipseAmount);
            RenderSettings.fogDensity = 0.012f + EclipseAmount * 0.01f;
            RenderSettings.ambientLight = Color.Lerp(LunarDayAmb, LunarEclAmb, EclipseAmount) * 0.55f;
            if (Camera.main != null)
                Camera.main.backgroundColor = Color.Lerp(new Color(0.02f, 0.03f, 0.06f), new Color(0.12f, 0.03f, 0.02f), EclipseAmount);

            if (earthProxyRenderer != null)
            {
                float ex = Mathf.Lerp(16.5f, 24.5f, Smoothstep(p, 0.28f, 0.76f));
                float ey = Mathf.Lerp(18.5f, 19.2f, EclipseAmount);
                earthProxyRenderer.transform.position = new Vector3(ex, ey, -74f);
                var mat = earthProxyRenderer.material;
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", Color.Lerp(Hex(0x3a6ab5), Hex(0xd84624), EclipseAmount) * (0.35f + EclipseAmount * 1.2f));
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", Color.Lerp(Hex(0x3a6ab5), Hex(0x8a2a18), EclipseAmount));
                mat.color = Color.Lerp(Hex(0x3a6ab5), Hex(0x8a2a18), EclipseAmount);
            }

            if (landerProxyRenderer != null)
            {
                bool show = missionTime >= 0f;
                landerProxyRenderer.enabled = show;
                if (show)
                {
                    float landing = Mathf.Clamp01(missionTime / 5.8f);
                    float altitude = 36f * (1f - landing) * (1f - landing);
                    var home = new Vector3(-6.5f, 3.2f, -14f);
                    landerProxyRenderer.transform.position = home + Vector3.up * altitude;
                    var mat = landerProxyRenderer.material;
                    float flame = landing < 1f ? (0.56f + 0.18f * Mathf.Sin(clock * 32f)) * (1f - Smoothstep(landing, 0.92f, 1f)) : 0f;
                    if (mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", Hex(0xffaa55) * flame);
                }
            }

            if (crystalRenderers != null)
            {
                for (int i = 0; i < crystalRenderers.Length; i++)
                {
                    var mr = crystalRenderers[i];
                    if (mr == null) continue;
                    float pulse = CrystalPower * (0.76f + 0.28f * Mathf.Sin(clock * (1.4f + i * 0.35f) + i * 1.9f));
                    var mat = mr.material;
                    if (mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", mat.color * pulse * 2.2f);
                    mr.transform.localScale = new Vector3(0.22f, 0.55f, 0.22f) * (0.85f + 0.35f * Mathf.Clamp01(CrystalPower));
                }
            }

            if (hoopFireflyLight == null)
            {
                // reuse field for lunar hoop glow (web lunarHoopLight 0.25+eclipse*1.55)
                var hl = new GameObject("LunarHoopLight");
                hl.transform.SetParent(fxRoot, false);
                hl.transform.position = TrainingGymConfig.HoopCenter;
                hoopFireflyLight = hl.AddComponent<Light>();
                hoopFireflyLight.type = LightType.Point;
                hoopFireflyLight.color = Hex(0xff7a4a);
                hoopFireflyLight.range = 8f;
            }
            hoopFireflyLight.intensity = 0.25f + EclipseAmount * 1.55f;
            _ = dt;
        }

        void ApplyBeach(float dt)
        {
            float p = progress;
            BeachLamp = SmoothRange(0.5f, 0.85f, p);
            Color sky = ColorFromStops(BeachSkyStops, p);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(sky, Hex(0x607485), 0.28f);
            RenderSettings.fogDensity = 0.008f + p * 0.006f;
            RenderSettings.ambientLight = sky * (0.42f - p * 0.12f + BeachLamp * 0.08f);
            if (Camera.main != null) Camera.main.backgroundColor = sky;

            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(SunLightStart, SunLightEnd, p);
                keyLight.intensity = 0.9f - p * 0.72f;
                keyLight.transform.rotation = Quaternion.Euler(18f + p * 28f, -55f, 0f);
            }
            if (fillLight != null)
            {
                fillLight.color = Color.Lerp(sky, HemiNight, 0.35f);
                fillLight.intensity = 0.58f - p * 0.18f + BeachLamp * 0.08f;
            }

            if (sunDiscRenderer != null)
            {
                sunDiscRenderer.transform.position = new Vector3(-18f + p * 2.5f, 8.5f - p * 10.5f, -48f);
                float opacity = 1f - SmoothRange(0.55f, 0.75f, p);
                var mat = sunDiscRenderer.material;
                Color disc = Color.Lerp(SunDiscStart, SunDiscEnd, SmoothRange(0.2f, 0.68f, p));
                disc.a = opacity;
                mat.color = disc;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", disc);
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", disc * (0.6f * opacity));
                sunDiscRenderer.enabled = opacity > 0.02f;
            }

            if (oceanRenderer != null)
            {
                var mat = oceanRenderer.material;
                Color ocean = Color.Lerp(OceanStart, OceanNight, p);
                mat.color = ocean;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ocean);
                oceanRenderer.transform.position = new Vector3(0f, -0.16f + Mathf.Sin(clock * 0.65f) * 0.025f, -39f);
            }

            if (lampLights != null)
            {
                foreach (var lamp in lampLights)
                {
                    if (lamp == null) continue;
                    lamp.intensity = BeachLamp * 1.45f;
                    lamp.color = BeachLamp > 0.2f ? Hex(0xffcf89) : Hex(0x4b4135);
                }
            }
            _ = dt;
        }

        string StageAt(float p, float eclipse)
        {
            switch (venueKind)
            {
                case VenuePresetKind.Rainforest:
                    if (p >= 0.52f) return "fireflyNight";
                    if (p >= 0.44f) return "pitchBlack";
                    if (p >= 0.22f) return "sunsetDusk";
                    return "afternoonSun";
                case VenuePresetKind.ChristmasEve:
                    float day = christmasDay;
                    if (day < 0.28f) return "christmasDusk";
                    if (day < 0.68f) return "christmasBlueHour";
                    return "christmasNight";
                case VenuePresetKind.LunarCrater:
                    if (eclipse > 0.65f) return "redEclipse";
                    if (p > 0.38f) return "landerDescent";
                    if (p > 0.18f) return "baseAwakening";
                    return "apolloDay";
                case VenuePresetKind.BeachSunset:
                    if (p < 0.25f) return "golden";
                    if (p < 0.50f) return "sunset";
                    if (p < 0.75f) return "dusk";
                    return "night";
                default:
                    return "idle";
            }
        }

        void TearDownFx()
        {
            if (fxRoot != null)
            {
                if (Application.isPlaying) Destroy(fxRoot.gameObject);
                else DestroyImmediate(fxRoot.gameObject);
                fxRoot = null;
            }
            foreach (var m in ownedMats)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            if (crystalMesh != null)
            {
                if (Application.isPlaying) Destroy(crystalMesh);
                else DestroyImmediate(crystalMesh);
                crystalMesh = null;
            }
            ownedMats.Clear();
            forestFirefliesPs = hoopFirefliesPs = snowPs = null;
            sunDiscRenderer = oceanRenderer = earthProxyRenderer = landerProxyRenderer = null;
            crystalRenderers = null;
            lampLights = null;
            keyLight = fillLight = hoopFireflyLight = treeFillLight = windowLight = null;
            bound = false;
        }

        static Color ColorFromStops(Color[] stops, float progress01)
        {
            float scaled = Mathf.Clamp01(progress01) * (stops.Length - 1);
            int i = Mathf.Min(stops.Length - 2, Mathf.FloorToInt(scaled));
            return Color.Lerp(stops[i], stops[i + 1], scaled - i);
        }

        static float SmoothRange(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static float Smoothstep(float x, float edge0, float edge1)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float SmoothDamp(float current, float target, ref float velocity, float smoothTime, float maxSpeed, float dt)
        {
            float st = Mathf.Max(0.0001f, smoothTime);
            float omega = 2f / st;
            float x = omega * dt;
            float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
            float change = current - target;
            float maxChange = maxSpeed * st;
            change = Mathf.Clamp(change, -maxChange, maxChange);
            float clampedTarget = current - change;
            float temp = (velocity + omega * change) * dt;
            velocity = (velocity - omega * temp) * exp;
            float output = clampedTarget + (change + temp) * exp;
            if ((target - current > 0f) == (output > target))
            {
                output = target;
                velocity = 0f;
            }
            return output;
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        static Color Hex(int hex)
        {
            float r = ((hex >> 16) & 0xff) / 255f;
            float g = ((hex >> 8) & 0xff) / 255f;
            float b = (hex & 0xff) / 255f;
            return new Color(r, g, b, 1f);
        }
    }
}
