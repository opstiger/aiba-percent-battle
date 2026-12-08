using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-01 · 1:1 port of src/rendering/meadow-weather.js score-driven alpine weather for flowerCourt.
    /// Stages (score/progress thresholds): cloudy → light-rain → wind-rain → cloudbreak → rainbow → golden-peaks.
    /// Exclusive new file — does not edit shared product controllers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TianshanWeatherController : MonoBehaviour
    {
        public event Action OnThunderFlash;

        // meadow-weather.js stages=[[.90,"golden-peaks"],[.64,"rainbow"],[.55,"cloudbreak"],[.36,"wind-rain"],[.18,"light-rain"],[0,"cloudy"]];
        public static readonly (float Cut, string Name)[] Stages =
        {
            (0.90f, "golden-peaks"),
            (0.64f, "rainbow"),
            (0.55f, "cloudbreak"),
            (0.36f, "wind-rain"),
            (0.18f, "light-rain"),
            (0.00f, "cloudy"),
        };

        const float WIND_DIR_X = 0.8819f;
        const float WIND_DIR_Z = 0.4714f;
        const int RainCountMobile = 980;
        const int RainCountDesktop = 2360;
        const float RainHeight = 17f;
        const uint RainSeed = 20261118u;

        // June 20 Kalajun sun path samples from meadow-weather.js
        static readonly float[,] SunPath =
        {
            {1185f, 24.01f, 280.39f}, {1200f, 21.32f, 282.72f}, {1215f, 18.66f, 285.03f},
            {1230f, 16.03f, 287.35f}, {1245f, 13.42f, 289.68f}, {1260f, 10.86f, 292.02f},
            {1275f, 8.34f, 294.39f}, {1290f, 5.86f, 296.80f}, {1305f, 3.44f, 299.25f},
        };
        const float CourtNorth = 325f;

        GameObject venueRoot;
        Transform fxRoot;
        ParticleSystem rainPs;
        MeshRenderer[] boltRenderers;
        MeshFilter rainbowFilter;
        MeshRenderer rainbowRenderer;
        MeshRenderer wetPlaneRenderer;
        readonly List<Material> peakMats = new List<Material>();
        readonly List<Material> cloudMats = new List<Material>();
        readonly List<Color> peakBaseColors = new List<Color>();

        float score01;
        float progress;
        float progressVel;
        float sunProgress;
        float sunProgressVel;
        float wetness;
        float previousRain;
        float clock;
        float wind;
        float flashAt = -100f;
        float strikePower = 1.2f;
        float strikeDur = 0.32f;
        int strikePulses = 1;
        float? stormAt;
        float? nextStrikeAt;
        float? thunderAt;
        int nextStrike;
        bool paused;
        TrainingGymRackRushDriver cachedDriver;
        bool bound;
        string stageName = "cloudy";

        // Live weather channels (meadowSky / meadowAir / meadowStorm equivalents)
        public float Clear { get; private set; }
        public float Gold { get; private set; }
        public float Rain { get; private set; }
        public float Wet { get; private set; }
        public float Rainbow { get; private set; }
        public float Mist { get; private set; }
        public float Bank { get; private set; }
        public float Beams { get; private set; }
        public float Flash { get; private set; }
        public float Blackout { get; private set; }
        public float Wind => wind;
        public string Stage => stageName;
        public float Progress => progress;
        public float Clock => clock;

        public void AttachToVenueRoot(GameObject flowerRoot)
        {
            venueRoot = flowerRoot;
            ResetOnSwitch();
            BuildFxHierarchy();
            CacheVenueMaterials();
            bound = true;
            ApplyVisuals();
        }

        public void SetShotProgress(float progress01, int makes)
        {
            score01 = Mathf.Clamp01(progress01);
            // makes retained for callers / Muse SFX wiring; weather drives off progress01 like meadow.score
            _ = makes;
        }

        public void SetPaused(bool value) => paused = value;

        /// <summary>
        /// Editor/verify helper: jump SmoothDamp state to current score so stage channels
        /// (clear/gold/rainbow) match score01 without waiting ~26s of maxSpeed 0.036.
        /// Runtime gameplay should not call this.
        /// </summary>
        public void SnapToScore()
        {
            progress = score01;
            sunProgress = score01;
            progressVel = 0f;
            sunProgressVel = 0f;
        }

        public void ResetOnSwitch()
        {
            score01 = progress = progressVel = sunProgress = sunProgressVel = 0f;
            wetness = previousRain = 0f;
            clock = 0f;
            wind = 0f;
            stormAt = thunderAt = nextStrikeAt = null;
            nextStrike = 0;
            flashAt = -100f;
            strikePower = 1.2f;
            strikeDur = 0.32f;
            strikePulses = 1;
            Flash = Blackout = 0f;
            stageName = "cloudy";
            paused = false;
            if (bound) ApplyVisuals();
        }

        public void StepTime(float dt)
        {
            if (!bound || paused) return;
            float step = Mathf.Max(0f, dt);
            clock += step;
            // Critically damped SmoothDamp toward score (meadow-weather.js update)
            const bool isBattle = false;
            progress = SmoothDamp(progress, score01, ref progressVel, isBattle ? 6.2f : 3.6f, isBattle ? 0.020f : 0.036f, step);
            sunProgress = SmoothDamp(sunProgress, score01, ref sunProgressVel, isBattle ? 8.5f : 4.8f, isBattle ? 0.015f : 0.028f, step);
            float p = progress;
            float rain = Curve(p, 0.17f, 0.24f) * Mathf.Lerp(0.42f, 1f, Curve(p, 0.33f, 0.43f)) * (1f - Curve(p, 0.525f, 0.635f));
            float clear = Curve(p, 0.53f, 0.795f);
            float gold = Curve(p, 0.767f, 0.907f);
            float fall = Mathf.Lerp(previousRain, rain, 0.5f);
            float evaporation = (0.056f + 0.12f * clear) * (1f - fall);
            wetness = Mathf.Clamp01(wetness + step * (fall * 0.35f * (1f - wetness) - evaporation * wetness));
            previousRain = rain;
            float wet = wetness;
            wind = (0.23f + 0.69f * rain + 0.15f * clear) * (0.84f + 0.18f * Mathf.Sin(clock * 1.55f) + 0.10f * Mathf.Sin(clock * 0.63f - 2f));
            float beams = Curve(p, 0.53f, 0.637f) * (1f - 0.68f * Curve(p, 0.72f, 0.93f));
            float rainbow = Curve(p, 0.575f, 0.654f) * (1f - Curve(p, 0.735f, 0.838f));
            float mist = Mathf.Lerp(0.77f + 0.32f * rain, 0.29f, clear);
            float bank = 1f - Curve(p, 0.48f, 0.78f);

            float anticipation = 0f;
            // Extended thunderstorm phase p ∈ [0.22, 0.64]
            if (p >= 0.22f && p < 0.64f)
            {
                if (!stormAt.HasValue)
                {
                    stormAt = clock;
                    nextStrikeAt = clock + 0.75f + StrikeHash(nextStrike + 1, 1.3f) * 1.65f;
                }
                if (nextStrikeAt.HasValue && clock >= nextStrikeAt.Value)
                {
                    nextStrike++;
                    float hPow = StrikeHash(nextStrike, 2.7f);
                    float hDur = StrikeHash(nextStrike, 4.1f);
                    float hGap = StrikeHash(nextStrike, 5.9f);
                    float hPulse = StrikeHash(nextStrike, 7.3f);
                    strikePower = Mathf.Lerp(0.85f, 1.55f, hPow);
                    strikeDur = Mathf.Lerp(0.22f, 0.48f, hDur);
                    strikePulses = hPulse > 0.62f ? 3 : (hPulse > 0.28f ? 2 : 1);
                    flashAt = clock;
                    float delay = 0.18f + StrikeHash(nextStrike, 9.1f) * 0.55f;
                    thunderAt = clock + delay;
                    OnThunderFlash?.Invoke();
                    float intensity = Mathf.Lerp(0.55f, 1f, rain);
                    float minGap = Mathf.Lerp(1.35f, 0.55f, intensity);
                    float maxGap = Mathf.Lerp(3.8f, 1.55f, intensity);
                    nextStrikeAt = clock + Mathf.Lerp(minGap, maxGap, Mathf.Pow(hGap, 1.1f));
                }
            }
            else
            {
                stormAt = null;
                nextStrikeAt = null;
            }

            if (thunderAt.HasValue && clock >= thunderAt.Value)
            {
                // Web calls playMeadowThunder here; Unity exposes OnThunderFlash at flash time for Muse SFX.
                thunderAt = null;
            }

            float age = clock - flashAt;
            float dur = strikeDur;
            float pow = strikePower;
            float env = 0f;
            if (age >= 0f && age < dur * 1.35f)
            {
                float uAge = age / dur;
                float primary = (1f - Curve(uAge, 0.08f, 0.78f)) * Mathf.Exp(-uAge * 1.35f);
                float restrike2 = strikePulses >= 2 ? Mathf.Exp(-Mathf.Pow((uAge - 0.42f) / 0.11f, 2f)) * 0.88f : 0f;
                float restrike3 = strikePulses >= 3 ? Mathf.Exp(-Mathf.Pow((uAge - 0.76f) / 0.13f, 2f)) * 0.64f : 0f;
                env = Mathf.Clamp(primary + restrike2 + restrike3, 0f, 1.25f);
            }
            float blackout = Mathf.Max(anticipation, (1f - Curve(age, 0.10f, dur * 1.85f + 0.35f)) * 0.92f * Mathf.Min(1f, pow * 0.75f));
            float flash = env * pow;

            Clear = clear; Gold = gold; Rain = rain; Wet = wet;
            Rainbow = rainbow; Mist = mist; Bank = bank; Beams = beams;
            Flash = flash; Blackout = blackout;

            stageName = "cloudy";
            for (int i = 0; i < Stages.Length; i++)
            {
                if (score01 >= Stages[i].Cut) { stageName = Stages[i].Name; break; }
            }

            ApplyVisuals();
            SimulateRain(step);
        }

        void Update()
        {
            if (!bound || !Application.isPlaying) return;
            // GRK-22 / PIT-02: self-read pause (do not rely on external SetPaused alone)
            if (cachedDriver == null)
                cachedDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            paused = cachedDriver != null && (cachedDriver.IsGameplayPaused || cachedDriver.IsInMenu);
            StepTime(Time.deltaTime);
        }

        void BuildFxHierarchy()
        {
            if (venueRoot == null) return;
            Transform existing = venueRoot.transform.Find("Grk01_TianshanWeatherFx");
            if (existing != null) DestroyImmediate(existing.gameObject);

            fxRoot = new GameObject("Grk01_TianshanWeatherFx").transform;
            fxRoot.SetParent(venueRoot.transform, false);

            BuildRain();
            BuildLightning();
            BuildRainbow();
            BuildWetPlane();
        }

        void BuildRain()
        {
            var go = new GameObject("alpineRain");
            go.transform.SetParent(fxRoot, false);
            rainPs = go.AddComponent<ParticleSystem>();
            var main = rainPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 1.7f;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = 0.018f;
            main.startSizeY = 0.55f;
            main.startSizeZ = 0.018f;
            main.startColor = new Color(0.64f, 0.75f, 0.84f, 0.72f);
            main.maxParticles = RainCountDesktop;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            var emission = rainPs.emission;
            emission.rateOverTime = 0f;

            var shape = rainPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(61f, 0.1f, 64f);

            var vol = rainPs.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            // slant from meadow-weather rain vertex: mix(.055,.49,wind) on X, .085 on Z, falling
            AnimationCurve zero = AnimationCurve.Constant(0, 1, 0);
            vol.x = new ParticleSystem.MinMaxCurve(0f);
            vol.y = new ParticleSystem.MinMaxCurve(-12f);
            vol.z = new ParticleSystem.MinMaxCurve(0f);

            var col = rainPs.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.64f, 0.75f, 0.84f), 0f), new GradientColorKey(new Color(0.64f, 0.75f, 0.84f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.55f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.4f;
            renderer.velocityScale = 0.08f;
            var rainMat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                       ?? Shader.Find("Sprites/Default"));
            ParticleSoftTextureUtil.BindSoftAdditive(rainMat);
            rainMat.color = new Color(0.64f, 0.75f, 0.84f, 0.85f);
            renderer.sharedMaterial = rainMat;
            rainPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void BuildLightning()
        {
            // Fork geometry from meadow-weather.js buildLightning (mesh, not LineRenderer — LineRenderer crashes under -nographics).
            Vector3[] mainPts =
            {
                new Vector3(0,48,0), new Vector3(3,38,0), new Vector3(-2,34,0), new Vector3(4,29,0),
                new Vector3(1,24,0), new Vector3(5,21,0), new Vector3(2,16,0), new Vector3(4,14,0),
                new Vector3(0,9,0), new Vector3(2,4,0), new Vector3(1,0,0),
            };
            Vector3 origin = new Vector3(14f, 11f, -128f);
            var go = new GameObject("alpineForkLightning");
            go.transform.SetParent(fxRoot, false);
            go.transform.localPosition = origin;
            var list = new System.Collections.Generic.List<MeshRenderer>();
            list.Add(CreateBoltMesh(go.transform, "main", mainPts, 1.85f));
            list.Add(CreateBoltMesh(go.transform, "branchL", new[]
            {
                mainPts[2], new Vector3(-9,29,0), new Vector3(-11,25,0), new Vector3(-16,24,0), new Vector3(-17,20,0), new Vector3(-22,18,0)
            }, 0.86f));
            list.Add(CreateBoltMesh(go.transform, "branchR", new[]
            {
                mainPts[3], new Vector3(10,29,0), new Vector3(13,25,0), new Vector3(12,21,0), new Vector3(17,19,0), new Vector3(19,15,0)
            }, 0.99f));
            boltRenderers = list.ToArray();
        }

        MeshRenderer CreateBoltMesh(Transform parent, string name, Vector3[] pts, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = (b - a);
                float len = dir.magnitude;
                if (len < 1e-4f) continue;
                Vector3 side = Vector3.Cross(dir.normalized, Vector3.forward);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(dir.normalized, Vector3.up);
                side = side.normalized * (width * (1f - i / (float)pts.Length * 0.79f) * 0.5f);
                int v = verts.Count;
                verts.Add(a - side); verts.Add(a + side); verts.Add(b - side); verts.Add(b + side);
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                tris.Add(v + 1); tris.Add(v + 3); tris.Add(v + 2);
            }
            var mesh = new Mesh { name = "Grk01Bolt_" + name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = new Color(0.85f, 0.92f, 1f, 0.9f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            return mr;
        }

        void BuildRainbow()
        {
            var go = new GameObject("alpineRainbowArc");
            go.transform.SetParent(fxRoot, false);
            // Arc behind far baseline looking toward peaks (meadow sky rainbow band)
            go.transform.localPosition = new Vector3(0f, 18f, -95f);
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            rainbowFilter = go.AddComponent<MeshFilter>();
            rainbowRenderer = go.AddComponent<MeshRenderer>();
            rainbowFilter.sharedMesh = BuildRainbowMesh(42f, 28f, 64);
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = Color.white;
            rainbowRenderer.sharedMaterial = mat;
            rainbowRenderer.enabled = false;
            rainbowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rainbowRenderer.receiveShadows = false;
        }

        static Mesh BuildRainbowMesh(float radius, float height, int segments)
        {
            // Semi-arc ribbon with spectral bands (7 bands)
            const int bands = 7;
            Color[] bandColors =
            {
                new Color(0.92f, 0.22f, 0.22f, 0.55f),
                new Color(0.95f, 0.48f, 0.12f, 0.55f),
                new Color(0.96f, 0.86f, 0.18f, 0.55f),
                new Color(0.28f, 0.78f, 0.32f, 0.55f),
                new Color(0.22f, 0.55f, 0.92f, 0.55f),
                new Color(0.35f, 0.28f, 0.85f, 0.55f),
                new Color(0.62f, 0.28f, 0.78f, 0.55f),
            };
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float bandW = 1.15f;
            for (int b = 0; b < bands; b++)
            {
                float r0 = radius + b * bandW;
                float r1 = r0 + bandW * 0.92f;
                int vBase = verts.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float ang = Mathf.PI * (0.08f + 0.84f * t); // arc
                    float x0 = Mathf.Cos(ang) * r0;
                    float y0 = Mathf.Sin(ang) * height * 0.55f;
                    float x1 = Mathf.Cos(ang) * r1;
                    float y1 = Mathf.Sin(ang) * height * 0.55f;
                    verts.Add(new Vector3(x0, y0, 0f));
                    verts.Add(new Vector3(x1, y1, 0f));
                    Color c = bandColors[b];
                    float edge = Mathf.SmoothStep(0f, 0.12f, t) * (1f - Mathf.SmoothStep(0.88f, 1f, t));
                    c.a *= edge;
                    cols.Add(c); cols.Add(c);
                }
                for (int i = 0; i < segments; i++)
                {
                    int i0 = vBase + i * 2;
                    tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                    tris.Add(i0 + 1); tris.Add(i0 + 3); tris.Add(i0 + 2);
                }
            }
            var mesh = new Mesh { name = "Grk01RainbowArc" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void BuildWetPlane()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "alpineWetCourtReflection";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(fxRoot, false);
            // Court mid plane — COURT.midZ=4.745, width~15, length~28
            go.transform.localPosition = new Vector3(0f, 0.025f, 4.745f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(15.24f, 28.65f, 1f);
            wetPlaneRenderer = go.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = new Color(0.65f, 0.73f, 0.79f, 0f);
            wetPlaneRenderer.sharedMaterial = mat;
            wetPlaneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            wetPlaneRenderer.receiveShadows = false;
        }

        void CacheVenueMaterials()
        {
            peakMats.Clear();
            cloudMats.Clear();
            peakBaseColors.Clear();
            if (venueRoot == null) return;
            foreach (var r in venueRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.IndexOf("snowPeaks", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("SnowPeaks", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("alpineFarSnowPeaks", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foreach (var m in r.materials)
                    {
                        if (m != null && m.HasProperty("_SkyPhase"))
                        {
                            peakMats.Add(m);
                            peakBaseColors.Add(m.HasProperty("_Color") ? m.color : Color.white);
                        }
                        else if (m != null && m.shader != null && m.shader.name.IndexOf("AlpineSnowPeaks", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            peakMats.Add(m);
                            peakBaseColors.Add(Color.white);
                        }
                    }
                }
                if (n.IndexOf("alpineOrographicClouds", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("alpineCloudSky", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foreach (var m in r.materials)
                        if (m != null) cloudMats.Add(m);
                }
            }
            // Also scan materials by shader name across all renderers
            if (peakMats.Count == 0)
            {
                foreach (var r in venueRoot.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var m in r.materials)
                    {
                        if (m != null && m.HasProperty("_GoldPhase") && m.HasProperty("_SkyPhase"))
                            peakMats.Add(m);
                    }
                }
            }
        }

        void SimulateRain(float dt)
        {
            if (rainPs == null) return;
            bool show = Rain > 0.018f;
            var emission = rainPs.emission;
            if (show)
            {
                if (!rainPs.isPlaying) rainPs.Play();
                float rate = Mathf.Lerp(0f, RainCountDesktop * 0.55f, Mathf.SmoothStep(0.015f, 0.35f, Rain));
                emission.rateOverTime = rate;
                var vol = rainPs.velocityOverLifetime;
                float slantX = Mathf.Lerp(0.055f, 0.49f, Mathf.Min(1f, wind));
                float slantZ = 0.085f;
                float fall = 10f + Rain * 5f;
                vol.x = new ParticleSystem.MinMaxCurve(slantX * fall * 0.55f);
                vol.y = new ParticleSystem.MinMaxCurve(-(fall));
                vol.z = new ParticleSystem.MinMaxCurve(slantZ * fall * 0.55f);
            }
            else
            {
                emission.rateOverTime = 0f;
                if (rainPs.isPlaying && Rain < 0.01f) rainPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        void ApplyVisuals()
        {
            // Snow peaks: _SkyPhase = clear, _GoldPhase = gold (AiBAAlpineSnowPeaks.shader)
            for (int i = 0; i < peakMats.Count; i++)
            {
                var m = peakMats[i];
                if (m == null) continue;
                if (m.HasProperty("_SkyPhase")) m.SetFloat("_SkyPhase", Clear);
                if (m.HasProperty("_GoldPhase")) m.SetFloat("_GoldPhase", Gold);
            }

            // Cloud bank density / blackout tint
            for (int i = 0; i < cloudMats.Count; i++)
            {
                var m = cloudMats[i];
                if (m == null) continue;
                if (m.HasProperty("_Color"))
                {
                    Color c = m.color;
                    float shade = Mathf.Lerp(1f, 0.35f, Blackout * 0.91f);
                    c.a = Mathf.Clamp01(0.25f + Bank * 0.55f + Mist * 0.2f);
                    c.r *= shade; c.g *= shade; c.b *= shade;
                    // lightning flash lift
                    c.r += Flash * 0.25f; c.g += Flash * 0.30f; c.b += Flash * 0.40f;
                    m.color = c;
                }
            }

            if (wetPlaneRenderer != null)
            {
                var mat = wetPlaneRenderer.sharedMaterial;
                if (mat != null)
                {
                    float a = Wet * 0.42f;
                    mat.color = new Color(0.65f, 0.73f, 0.79f, a);
                    wetPlaneRenderer.enabled = a > 0.01f;
                }
            }

            if (rainbowRenderer != null)
            {
                bool on = Rainbow > 0.003f;
                rainbowRenderer.enabled = on;
                if (on)
                {
                    var mat = rainbowRenderer.sharedMaterial;
                    if (mat != null)
                    {
                        Color c = mat.color;
                        c.a = Mathf.Clamp01(Rainbow * 0.95f);
                        mat.color = c;
                    }
                }
            }

            bool boltOn = Flash > 0.035f;
            if (boltRenderers != null)
            {
                for (int i = 0; i < boltRenderers.Length; i++)
                {
                    if (boltRenderers[i] == null) continue;
                    boltRenderers[i].enabled = boltOn;
                    if (boltOn && boltRenderers[i].sharedMaterial != null)
                    {
                        Color c = new Color(0.85f, 0.92f, 1f, Mathf.Clamp01(Flash * 0.85f));
                        boltRenderers[i].sharedMaterial.color = c;
                    }
                }
            }

            // Ambient flash / blackout for whole scene feel
            if (Flash > 0.05f)
                RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, new Color(0.58f, 0.70f, 0.98f), Mathf.Clamp01(Flash * 0.35f));
        }

        // --- Math helpers matching THREE.MathUtils / meadow-weather.js ---
        public static float Curve(float x, float a, float b)
        {
            if (Mathf.Approximately(a, b)) return x < a ? 0f : 1f;
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float SmoothDamp(float current, float target, ref float velocity, float smoothTime, float maxSpeed, float dt)
        {
            if (dt <= 0f) return current;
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

        static float StrikeHash(int n, float salt)
        {
            float v = Mathf.Sin(n * 127.1f + salt * 311.7f) * 43758.5453123f;
            return v - Mathf.Floor(v);
        }

        public Vector3 SampleSunDirection()
        {
            // moveSun(w, sunProgress)
            float p = sunProgress;
            float minute = 1185f + 34f * Curve(p, 0.08f, 0.63f) + 86f * Curve(p, 0.60f, 1f);
            int i = Mathf.Min(SunPath.GetLength(0) - 2, Mathf.FloorToInt((minute - 1185f) / 15f));
            float start = SunPath[i, 0], a0 = SunPath[i, 1], b0 = SunPath[i, 2];
            float end = SunPath[i + 1, 0], a1 = SunPath[i + 1, 1], b1 = SunPath[i + 1, 2];
            float t = (minute - start) / (end - start);
            float elevation = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, t);
            float angle = Mathf.Deg2Rad * (Mathf.Lerp(b0, b1, t) - CourtNorth);
            return new Vector3(Mathf.Sin(angle) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(angle) * Mathf.Cos(elevation));
        }
    }
}
