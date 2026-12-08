using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-01 · 1:1 port of flowerCourt bloom + dandelion fluff from
    /// src/rendering/environments.js (buildFlowerCourt / updateFlowerCourt / bloomOnScore)
    /// and src/rendering/world-wonders.js (dandelionSeeds).
    /// Exclusive new file — does not edit shared product controllers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TianshanBloomAndDandelionController : MonoBehaviour
    {
        // COURT / HOOP from src/data/game-config.js
        const float NearBaseline = -9.58f;
        const float FarBaseline = 19.07f;
        const float MidZ = 4.745f;
        const float HoopY = 3.05f;
        const float HoopZ = -8f;
        const float BoardZ = -8.62f;
        const float FootZ = BoardZ - 1.62f;
        const float WIND_DIR_X = 0.8819f;
        const float WIND_DIR_Z = 0.4714f;
        const float WIND_PERP_X = -0.4714f;
        const float WIND_PERP_Z = 0.8819f;

        struct FlowerForm
        {
            public int Petals;
            public float Length, Width, Lift, Center;
            public Color[] Swatches;
            public Color Pollen;
        }

        struct FlowerInstance
        {
            public Vector3 Pos;
            public Vector3 Axis;
            public float Height;
            public float Size;
            public float Stem;
            public float Rot;
            public float Phase;
            public float Speed;
            public float Grow; // -0.6..1 like JS (negative = waiting to pop)
            public int FormIndex;
            public string Part; // ground / support / board / rim / ambient
            public Transform Visual;
            public float RestScale;
        }

        GameObject venueRoot;
        Transform fxRoot;
        readonly List<FlowerInstance> flowers = new List<FlowerInstance>();
        ParticleSystem dandelionPs;
        Material[] flowerMats;

        float revealProgress;
        float visualProgress;
        float visualVel;
        float pulse;
        float clock;
        float windAmp = 0.35f;
        int totalMakes;
        bool paused;
        TrainingGymRackRushDriver cachedDriver;
        TianshanWeatherController cachedWeather;
        RackRushSession subscribedSession;
        bool noticeSubscribed;
        bool bound;
        bool mobile = true; // iOS target → mobile counts

        public float VisualProgress => visualProgress;
        public float RevealProgress => revealProgress;
        public int VisibleFlowerCount { get; private set; }
        public int StructureFlowerCount { get; private set; }

        static readonly FlowerForm[] Forms =
        {
            // FLOWER_FORMS from environments.js
            new FlowerForm {
                Petals = 10, Length = 1f, Width = 0.37f, Lift = 0.02f, Center = 0.32f,
                Swatches = new[] { Hex(0xf7ecd8), Hex(0xfff8e7), Hex(0xe9e3cf) },
                Pollen = Hex(0xe2ae41)
            },
            new FlowerForm {
                Petals = 5, Length = 1.12f, Width = 0.83f, Lift = 0.13f, Center = 0.25f,
                Swatches = new[] { Hex(0xbd6f9c), Hex(0xd887a7), Hex(0xd794b6) },
                Pollen = Hex(0xe9c779)
            },
            new FlowerForm {
                Petals = 5, Length = 0.83f, Width = 0.67f, Lift = 0.29f, Center = 0.30f,
                Swatches = new[] { Hex(0xf2c63f), Hex(0xefb234), Hex(0xf8d457) },
                Pollen = Hex(0xba8233)
            },
            new FlowerForm {
                Petals = 6, Length = 0.93f, Width = 0.63f, Lift = 0.09f, Center = 0.24f,
                Swatches = new[] { Hex(0xb49acb), Hex(0x9d83b5), Hex(0xc3add1) },
                Pollen = Hex(0xe4c471)
            },
        };

        public void AttachToVenueRoot(GameObject flowerRoot)
        {
            venueRoot = flowerRoot;
            ResetOnSwitch();
            BuildFx();
            bound = true;
            ApplyVisibility();
        }

        public void OnShotMade(int makes, int points = 3)
        {
            totalMakes = Mathf.Max(0, makes);
            // bloomOnScore(points) from environments.js
            float value = points > 0 ? points : 3f;
            float bump = value >= 10f ? 0.055f : (value >= 5f ? 0.032f : 0.019f);
            revealProgress = Mathf.Clamp01(revealProgress + bump);
            pulse = 1f;
        }

        /// <summary>Drive bloom from overall shot progress01 (updateFlowerCourt progress).</summary>
        public void SetShotProgress(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            // state.revealProgress = max(reveal, pow(progress, .88))
            revealProgress = Mathf.Max(revealProgress, Mathf.Pow(p, 0.88f));
        }

        public void SetWind(float wind) => windAmp = wind;

        public void SetPaused(bool value) => paused = value;

        public void SnapReveal()
        {
            visualProgress = revealProgress;
            visualVel = 0f;
        }

        public void ResetOnSwitch()
        {
            cachedWeather = null;
            revealProgress = visualProgress = visualVel = 0f;
            pulse = 0f;
            clock = 0f;
            totalMakes = 0;
            paused = false;
            for (int i = 0; i < flowers.Count; i++)
            {
                var f = flowers[i];
                f.Grow = 0f;
                if (f.Visual != null)
                {
                    f.Visual.localScale = Vector3.zero;
                    f.Visual.gameObject.SetActive(false);
                }
                flowers[i] = f;
            }
            VisibleFlowerCount = StructureFlowerCount = 0;
            if (dandelionPs != null)
            {
                dandelionPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void StepTime(float dt)
        {
            if (!bound || paused) return;
            float step = Mathf.Max(0f, dt);
            clock += step;
            // smoothDamp visualProgress → revealProgress (battle false defaults)
            visualProgress = TianshanWeatherController.SmoothDamp(
                visualProgress, revealProgress, ref visualVel, 2.2f, 0.08f, step);

            float groundT = Mathf.Clamp01(visualProgress / 0.96f);
            float structureT = SmoothRange(0.16f, 0.91f, visualProgress);

            int groundTarget = Mathf.FloorToInt(groundT * CountByPart("ground"));
            int structureTarget = Mathf.FloorToInt(structureT * CountByPart("structure"));
            int ambientTarget = Mathf.FloorToInt(groundT * CountByPart("ambient"));

            RevealLayer("ground", groundTarget);
            RevealLayer("structure", structureTarget);
            RevealLayer("ambient", ambientTarget);

            // Grow pops: d.grow = min(1, grow + dt*(1.8+speed)); scale = pow(grow,.76)
            for (int i = 0; i < flowers.Count; i++)
            {
                var f = flowers[i];
                if (f.Visual == null || !f.Visual.gameObject.activeSelf) continue;
                if (f.Grow < 1f)
                {
                    f.Grow = Mathf.Min(1f, f.Grow + step * (1.8f + f.Speed));
                    flowers[i] = f;
                }
                float grow = Mathf.Max(0f, f.Grow);
                float scale = Mathf.Max(0.001f, Mathf.Pow(grow, 0.76f));
                // Wind sway (GPU flowerFlex equivalent on CPU for exclusive controller)
                float sway = windAmp * 0.88f;
                float gust = Mathf.Sin(clock * 1.55f + f.Phase) * 0.55f + Mathf.Sin(clock * 0.63f + f.Rot) * 0.35f;
                Vector3 windPush = new Vector3(
                    WIND_DIR_X * sway * gust * scale * 0.12f,
                    0f,
                    WIND_DIR_Z * sway * gust * scale * 0.12f);
                Vector3 perp = new Vector3(
                    WIND_PERP_X * sway * Mathf.Sin(clock * 2.1f + f.Phase) * 0.04f * scale,
                    0f,
                    WIND_PERP_Z * sway * Mathf.Sin(clock * 2.1f + f.Phase) * 0.04f * scale);
                f.Visual.localPosition = f.Pos + windPush + perp;
                f.Visual.localScale = Vector3.one * (f.RestScale * scale);
                // slight lean into wind
                f.Visual.localRotation = Quaternion.LookRotation(
                    Vector3.forward + windPush * 2.5f,
                    Vector3.up) * Quaternion.Euler(0f, f.Rot * Mathf.Rad2Deg, 0f);
            }

            pulse = Mathf.Max(0f, pulse - step * 2.5f);
            UpdateDandelions();
            CountVisible();
        }

        void Update()
        {
            if (!bound || !Application.isPlaying) return;
            // GRK-22 / PIT-02: self-read pause (do not rely on external SetPaused alone)
            if (cachedDriver == null)
                cachedDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            paused = cachedDriver != null && (cachedDriver.IsGameplayPaused || cachedDriver.IsInMenu);
            TrySubscribeMakes();
            SyncWindFromWeather();
            StepTime(Time.deltaTime);
        }

        void OnDisable() => UnsubscribeMakes();

        void OnDestroy() => UnsubscribeMakes();

        void SyncWindFromWeather()
        {
            if (cachedWeather == null)
            {
                if (venueRoot != null)
                    venueRoot.TryGetComponent(out cachedWeather);
                if (cachedWeather == null)
                    cachedWeather = FindFirstObjectByType<TianshanWeatherController>();
            }
            if (cachedWeather != null)
                SetWind(cachedWeather.Wind);
        }

        void TrySubscribeMakes()
        {
            if (cachedDriver == null) return;
            var session = cachedDriver.Session;
            if (session == null) return;
            if (noticeSubscribed && subscribedSession == session) return;
            UnsubscribeMakes();
            subscribedSession = session;
            subscribedSession.NoticePublished += HandleNotice;
            noticeSubscribed = true;
        }

        void UnsubscribeMakes()
        {
            if (noticeSubscribed && subscribedSession != null)
                subscribedSession.NoticePublished -= HandleNotice;
            noticeSubscribed = false;
            subscribedSession = null;
        }

        void HandleNotice(RackRushNotice notice)
        {
            if (!bound || paused) return;
            if (notice.kind != RackRushEvent.ShotResolved || !notice.made) return;
            // Live bloomOnScore closed loop (Pack B2) — no Editor hand-feed.
            int makes = cachedDriver != null && cachedDriver.Session != null
                ? cachedDriver.Session.Makes
                : totalMakes + 1;
            OnShotMade(makes, notice.points > 0 ? notice.points : 3);
        }

        void BuildFx()
        {
            if (venueRoot == null) return;
            Transform existing = venueRoot.transform.Find("Grk01_TianshanBloomFx");
            if (existing != null) DestroyImmediate(existing.gameObject);

            fxRoot = new GameObject("Grk01_TianshanBloomFx").transform;
            fxRoot.SetParent(venueRoot.transform, false);

            EnsureMats();
            flowers.Clear();
            var rng = new Mulberry32(0x46a3b27du); // GAME_SEED^0x46a3b27d pattern simplified to const seed for determinism

            BuildGroundFlowers(rng);
            BuildStructureFlowers(rng);
            BuildAmbientClusters(rng);
            BuildDandelionParticles(rng);
        }

        void EnsureMats()
        {
            flowerMats = new Material[Forms.Length + 1];
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            for (int i = 0; i < Forms.Length; i++)
            {
                flowerMats[i] = new Material(sh) { color = Forms[i].Swatches[0] };
            }
            flowerMats[Forms.Length] = new Material(sh) { color = new Color(0.45f, 0.58f, 0.28f, 1f) }; // stem green
        }

        void BuildGroundFlowers(Mulberry32 rng)
        {
            // quantity=mobile?340:720 — use mobile counts for iOS
            int quantity = mobile ? 340 : 720;
            int outer = Mathf.FloorToInt(quantity * 0.64f);
            int edges = Mathf.FloorToInt(quantity * 0.20f);
            for (int i = 0; i < quantity; i++)
            {
                int slot = (i * 37) % quantity;
                int side = (i % 2 == 0) ? 1 : -1;
                float x, z, height, size;
                if (slot < outer)
                {
                    int q = i % 4;
                    if (q == 0) { x = rng.Range(-14f, 14f); z = rng.Range(FarBaseline + 0.7f, FarBaseline + 11f); }
                    else if (q == 1) { x = -rng.Range(8f, 14f); z = rng.Range(NearBaseline - 4f, FarBaseline + 5f); }
                    else if (q == 2) { x = rng.Range(8f, 14f); z = rng.Range(NearBaseline - 4f, FarBaseline + 5f); }
                    else { x = rng.Range(-14f, 14f); z = rng.Range(NearBaseline - 8f, NearBaseline - 0.7f); }
                    height = Mathf.Clamp(rng.Range(0.115f, 0.33f), 0.115f, 0.33f);
                    size = rng.Range(0.062f, 0.118f);
                }
                else if (slot < outer + edges)
                {
                    if (i % 3 == 0)
                    {
                        x = side * rng.Range(6.53f, 7.43f);
                        z = rng.Range(NearBaseline + 0.2f, FarBaseline - 0.25f);
                    }
                    else
                    {
                        float baseline = (i % 3 == 1) ? FarBaseline : NearBaseline;
                        x = rng.Range(-7.19f, 7.19f);
                        z = baseline + ((i % 3 == 1) ? -1f : 1f) * rng.Range(0.17f, 0.99f);
                    }
                    height = Mathf.Clamp(rng.Range(0.078f, 0.21f), 0.078f, 0.21f);
                    size = rng.Range(0.056f, 0.098f);
                }
                else
                {
                    // in-court low clovers / dwarf buttercups / short dandelions
                    x = rng.Range(-7.15f, 7.15f);
                    z = rng.Range(NearBaseline + 0.45f, FarBaseline - 0.45f);
                    height = Mathf.Clamp(rng.Range(0.042f, 0.112f), 0.042f, 0.112f);
                    size = rng.Range(0.046f, 0.078f);
                }
                int form = Mathf.FloorToInt((Mathf.Sin(z * 0.59f + x * 0.54f) + 1f) * 1.84f) % Forms.Length;
                if (rng.Value() >= 0.67f) form = rng.NextInt(Forms.Length);
                SpawnFlower(new Vector3(x, 0.012f, z), Vector3.up, height, size, form, "ground", rng);
            }
        }

        void BuildStructureFlowers(Mulberry32 rng)
        {
            int boardCount = mobile ? 15 : 27;
            int supportCount = mobile ? 32 : 62;
            int rimCount = mobile ? 6 : 10;

            for (int i = 0; i < supportCount; i++)
            {
                float t = i / (float)Mathf.Max(1, supportCount - 1);
                float angle = t * Mathf.PI * 13f;
                float leg = Mathf.Min(t / 0.73f, 1f);
                float reach = Mathf.Max(0f, (t - 0.73f) / 0.27f);
                float x = -0.62f + 0.52f * leg + 0.10f * reach + 0.087f * Mathf.Cos(angle);
                float z = FootZ + 0.07f * leg + reach * 1.50f + 0.087f * Mathf.Sin(angle);
                float y = 0.15f + leg * 3.36f;
                var axis = new Vector3(Mathf.Cos(angle) * 0.7f, 0.66f, Mathf.Sin(angle) * 0.55f).normalized;
                SpawnFlower(new Vector3(x, y, z), axis, rng.Range(0.13f, 0.28f), rng.Range(0.065f, 0.11f), rng.NextInt(Forms.Length), "structure", rng);
            }

            for (int i = 0; i < boardCount; i++)
            {
                float t = i / (float)Mathf.Max(1, boardCount - 1);
                float x = t < 0.56f ? -0.93f : (t < 0.87f ? rng.Range(-0.89f, -0.34f) : rng.Range(0.76f, 0.93f));
                float y = t < 0.56f ? 3.03f + t / 0.56f * 1.01f : 4.045f;
                var axis = new Vector3(x * 0.43f, 1f, 0.18f).normalized;
                SpawnFlower(new Vector3(x, y, BoardZ - 0.035f), axis, rng.Range(0.12f, 0.28f), rng.Range(0.078f, 0.13f), rng.NextInt(Forms.Length), "structure", rng);
            }

            for (int i = 0; i < rimCount; i++)
            {
                float a = Mathf.PI + i / (float)Mathf.Max(1, rimCount - 1) * Mathf.PI;
                float dx = Mathf.Cos(a), dz = Mathf.Sin(a);
                var axis = new Vector3(dx * 0.68f, -0.22f, dz * 0.68f).normalized;
                SpawnFlower(new Vector3(0.315f * dx, HoopY, HoopZ + 0.315f * dz), axis,
                    rng.Range(0.092f, 0.20f), rng.Range(0.052f, 0.088f), rng.NextInt(Forms.Length), "structure", rng);
            }
        }

        void BuildAmbientClusters(Mulberry32 rng)
        {
            // foreground clusters from environments.js
            Vector2[] foreground =
            {
                new Vector2(-6.9f, -2.9f), new Vector2(-8.4f, 0.1f), new Vector2(8.65f, 1.15f),
                new Vector2(8.2f, 2.30f), new Vector2(7.85f, 4.45f), new Vector2(-7.9f, 5.9f),
                new Vector2(7.8f, 9.4f), new Vector2(-8.4f, 12.2f), new Vector2(4.85f, 13.8f),
                new Vector2(-2.2f, 18.8f),
            };
            int per = mobile ? 10 : 16;
            for (int c = 0; c < foreground.Length; c++)
            {
                int main = rng.NextInt(Forms.Length);
                for (int i = 0; i < per; i++)
                {
                    float x = foreground[c].x + (rng.Value() + rng.Value() - 1f) * 1.16f;
                    float z = foreground[c].y + (rng.Value() + rng.Value() - 1f) * 1.34f;
                    float height = Mathf.Clamp(rng.Range(0.11f, 0.32f), 0.11f, 0.32f);
                    float size = rng.Range(0.064f, 0.122f);
                    int form = rng.Value() < 0.78f ? main : rng.NextInt(Forms.Length);
                    SpawnFlower(new Vector3(x, 0.012f, z), Vector3.up, height, size, form, "ambient", rng);
                }
            }
        }

        void SpawnFlower(Vector3 pos, Vector3 axis, float height, float size, int formIndex, string part, Mulberry32 rng)
        {
            formIndex = Mathf.Clamp(formIndex, 0, Forms.Length - 1);
            var form = Forms[formIndex];
            var go = new GameObject($"flower_{part}_{flowers.Count}");
            go.transform.SetParent(fxRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.zero;
            go.SetActive(false);

            // Simple stem + head proxy (GPU instancing of full petal geo is the Web path;
            // Unity exclusive controller uses lightweight meshes — labelled engineering diff in report)
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(stem.GetComponent<Collider>());
            stem.name = "stem";
            stem.transform.SetParent(go.transform, false);
            stem.transform.localPosition = axis.normalized * (height * 0.5f);
            stem.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            stem.transform.localScale = new Vector3(size * 0.08f, height * 0.5f, size * 0.08f);
            stem.GetComponent<MeshRenderer>().sharedMaterial = flowerMats[Forms.Length];

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(head.GetComponent<Collider>());
            head.name = "head";
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = axis.normalized * height;
            float headScale = size * form.Center * 1.72f;
            head.transform.localScale = new Vector3(headScale * 1.6f, headScale * 0.7f, headScale * 1.6f);
            head.GetComponent<MeshRenderer>().sharedMaterial = flowerMats[formIndex];

            // Petal discs around head for silhouette
            int petals = Mathf.Min(form.Petals, 3);
            for (int j = 0; j < petals; j++)
            {
                var petal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(petal.GetComponent<Collider>());
                petal.name = $"petal_{j}";
                petal.transform.SetParent(go.transform, false);
                float ang = j * Mathf.PI * 2f / petals;
                Vector3 radial = Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), axis.normalized).normalized;
                if (radial.sqrMagnitude < 1e-4f) radial = Vector3.right;
                petal.transform.localPosition = axis.normalized * height + radial * (size * form.Length * 0.55f) + Vector3.up * (size * form.Lift * 0.2f);
                petal.transform.localScale = new Vector3(size * form.Width * 0.55f, size * 0.18f, size * form.Length * 0.55f);
                var mat = new Material(flowerMats[formIndex]);
                mat.color = form.Swatches[j % form.Swatches.Length];
                petal.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            flowers.Add(new FlowerInstance
            {
                Pos = pos,
                Axis = axis.normalized,
                Height = height,
                Size = size,
                Stem = size * 0.08f,
                Rot = rng.Range(0f, Mathf.PI * 2f),
                Phase = rng.Value() * 10f,
                Speed = rng.Range(0.4f, 1.6f),
                Grow = 0f,
                FormIndex = formIndex,
                Part = part,
                Visual = go.transform,
                RestScale = 1f,
            });
        }

        void BuildDandelionParticles(Mulberry32 rng)
        {
            var go = new GameObject("alpineDandelionSeeds");
            go.transform.SetParent(fxRoot, false);
            dandelionPs = go.AddComponent<ParticleSystem>();
            int total = mobile ? 280 : 680; // world-wonders.js dandelionSeeds
            var main = dandelionPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = total;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
            main.startColor = new Color(0.99f, 0.975f, 0.90f, 0.90f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.015f; // drift upward

            var emission = dandelionPs.emission;
            emission.rateOverTime = 0f;

            var shape = dandelionPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(21f, 0.8f, 26f);
            go.transform.localPosition = new Vector3(0f, 0.4f, MidZ);

            var vol = dandelionPs.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(WIND_DIR_X * 0.8f);
            vol.y = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            vol.z = new ParticleSystem.MinMaxCurve(WIND_DIR_Z * 0.8f);

            var noise = dandelionPs.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.18f;
            noise.scrollSpeed = 0.12f;

            var col = dandelionPs.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.99f, 0.975f, 0.90f), 0f), new GradientColorKey(new Color(0.99f, 0.975f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.14f), new GradientAlphaKey(0.55f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var seedMat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                       ?? Shader.Find("Sprites/Default"));
            ParticleSoftTextureUtil.BindSoftAdditive(seedMat);
            seedMat.color = new Color(0.99f, 0.975f, 0.90f, 0.9f);
            renderer.sharedMaterial = seedMat;
            dandelionPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void UpdateDandelions()
        {
            if (dandelionPs == null) return;
            // emergeFade = .36+.64*smoothstep(emerges, emerges+.22, bloom)
            float bloom = visualProgress;
            float emit = bloom < 0.02f ? 0f : Mathf.Lerp(4f, mobile ? 28f : 55f, Mathf.SmoothStep(0f, 0.55f, bloom));
            var emission = dandelionPs.emission;
            emission.rateOverTime = emit;
            if (emit > 0.5f && !dandelionPs.isPlaying) dandelionPs.Play();
            if (emit < 0.2f && dandelionPs.isPlaying) dandelionPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            var vol = dandelionPs.velocityOverLifetime;
            float gust = windAmp;
            vol.x = new ParticleSystem.MinMaxCurve(WIND_DIR_X * (0.6f + 2.2f * gust));
            vol.y = new ParticleSystem.MinMaxCurve(0.16f + 0.8f * gust, 0.55f + 1.45f * gust);
            vol.z = new ParticleSystem.MinMaxCurve(WIND_DIR_Z * (0.6f + 2.2f * gust));
        }

        void RevealLayer(string partKey, int target)
        {
            // Parts: ground / ambient share groundT; structure uses structureT
            string match = partKey == "structure" ? "structure" : partKey;
            int seen = 0;
            for (int i = 0; i < flowers.Count; i++)
            {
                var f = flowers[i];
                if (f.Part != match) continue;
                bool shouldShow = seen < target;
                seen++;
                if (f.Visual == null) continue;
                if (shouldShow && !f.Visual.gameObject.activeSelf)
                {
                    f.Visual.gameObject.SetActive(true);
                    // setFlowerLayerTarget: grow = -min(.60,(i-old)*.022) then animates up → scale pop
                    f.Grow = -Mathf.Min(0.60f, (seen - target + target) * 0.022f); // newly born start slightly negative
                    f.Grow = -0.05f; // pop-in
                    flowers[i] = f;
                }
                else if (!shouldShow && f.Visual.gameObject.activeSelf)
                {
                    // Web only grows target upward; we keep revealed flowers once shown for a session
                    // unless ResetOnSwitch. Do not hide already-revealed.
                }
            }
        }

        int CountByPart(string part)
        {
            int n = 0;
            for (int i = 0; i < flowers.Count; i++)
                if (flowers[i].Part == part) n++;
            return n;
        }

        void CountVisible()
        {
            int g = 0, s = 0;
            for (int i = 0; i < flowers.Count; i++)
            {
                if (flowers[i].Visual == null || !flowers[i].Visual.gameObject.activeSelf) continue;
                if (flowers[i].Part == "structure") s++;
                else g++;
            }
            VisibleFlowerCount = g;
            StructureFlowerCount = s;
        }

        void ApplyVisibility() { /* initial all hidden via Reset */ }

        static float SmoothRange(float a, float b, float x)
        {
            return TianshanWeatherController.Curve(x, a, b);
        }

        static Color Hex(int hex)
        {
            float r = ((hex >> 16) & 0xff) / 255f;
            float g = ((hex >> 8) & 0xff) / 255f;
            float b = (hex & 0xff) / 255f;
            return new Color(r, g, b, 1f);
        }

        /// <summary>Deterministic mulberry32 matching environments.js RNG family.</summary>
        sealed class Mulberry32
        {
            uint state;
            public Mulberry32(uint seed) { state = seed; }
            public float Value()
            {
                state += 0x6D2B79F5u;
                uint z = state;
                z = (z ^ (z >> 15)) * (1u | z);
                z ^= z + (z ^ (z >> 7)) * (61u | z);
                return ((z ^ (z >> 14)) >> 0) / 4294967296f;
            }
            public float Range(float a, float b) => a + Value() * (b - a);
            public int NextInt(int n) => Mathf.Clamp(Mathf.FloorToInt(Value() * n), 0, Mathf.Max(0, n - 1));
        }
    }
}
