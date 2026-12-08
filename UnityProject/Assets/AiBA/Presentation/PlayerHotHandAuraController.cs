using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-13 · Player-body Hot Hand aura (foot flame rings + wrist micro-glow).
    /// Thresholds 1:1 with Web <c>src/hot-hand.js</c> <c>levelFor</c>:
    /// streak &gt;= 8 → level 3, &gt;= 5 → 2, &gt;= 3 → 1, else 0.
    /// Body aura fills the player-side gap; ball rainbow trail stays GRK-04
    /// <see cref="BallStreakTrailController"/> / GymHook; rim burst stays AGY
    /// <see cref="ShotStreakVfxController"/> (PIT-04).
    /// Auto-mounts via RuntimeInitialize; binds HotHand.CurrentStreak + NoticePublished
    /// without editing dirty RackRushSession / TrainingGymRackRushDriver.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHotHandAuraController : MonoBehaviour
    {
        public const int StreakLevel1 = 3;
        public const int StreakLevel2 = 5;
        public const int StreakLevel3 = 8;

        /// <summary>Web hot-hand.js levelFor.</summary>
        public static int LevelForStreak(int streak)
        {
            if (streak >= StreakLevel3) return 3;
            if (streak >= StreakLevel2) return 2;
            if (streak >= StreakLevel1) return 1;
            return 0;
        }

        /// <summary>Web hot-hand.js heatFor.</summary>
        public static float HeatForLevel(int level)
        {
            if (level >= 3) return 1f;
            if (level == 2) return 0.68f;
            if (level == 1) return 0.34f;
            return 0f;
        }

        private static readonly Color[] RingColors =
        {
            new Color(1.00f, 0.48f, 0.11f, 0.85f), // level1 orange #ff7b1c-ish
            new Color(1.00f, 0.82f, 0.25f, 0.92f), // level2 gold #ffd23f
            new Color(1.00f, 0.95f, 0.66f, 1.00f)  // level3 white-hot
        };

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;
        private bool built;

        private int streak;
        private int level;
        private float heat;       // smoothed display heat 0..1 (Web tick lerp)
        private float targetHeat;
        private Vector3 shooterWorld = new Vector3(0f, 0f, -0.05f); // overwritten via CurrentShooterOrigin (PIT-03)
        private bool verifyOverrideOrigin;
        private Vector3 verifyOrigin;
        private bool verifyForcedActive;

        private Transform auraRoot;
        private Transform[] flameRings = new Transform[3];
        private MeshRenderer[] ringRenderers = new MeshRenderer[3];
        private Material[] ringMats = new Material[3];
        private ParticleSystem footEmbers;
        private ParticleSystem wristLeftPs;
        private ParticleSystem wristRightPs;
        private Light footPoint;
        private Material emberMat;
        private Material wristMat;

        public int CurrentStreak => streak;
        public int CurrentLevel => level;
        public float CurrentHeat => heat;
        public float TargetHeat => targetHeat;
        public bool IsBuilt => built;
        public bool IsAuraVisible => built && heat > 0.02f && level > 0;
        public int ActiveRingCount
        {
            get
            {
                if (!built) return 0;
                int n = 0;
                for (int i = 0; i < 3; i++)
                    if (flameRings[i] != null && flameRings[i].gameObject.activeSelf) n++;
                return n;
            }
        }
        public int FootEmberParticleCount => footEmbers != null ? footEmbers.particleCount : 0;
        public int WristParticleCount
        {
            get
            {
                int n = 0;
                if (wristLeftPs != null) n += wristLeftPs.particleCount;
                if (wristRightPs != null) n += wristRightPs.particleCount;
                return n;
            }
        }
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsNoticeSubscribed => noticeSubscribed;
        public Vector3 ShooterWorld => shooterWorld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<PlayerHotHandAuraController>() != null) return;
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            driver.gameObject.AddComponent<PlayerHotHandAuraController>();
        }

        private void Awake()
        {
            EnsureBuilt();
            ResolveDriver();
        }

        private void OnEnable()
        {
            ResolveDriver();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveDriver();
            TrySubscribe();
            SyncFromDriver(force: true);
            SyncPause();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            DestroyOwned(emberMat);
            DestroyOwned(wristMat);
            for (int i = 0; i < ringMats.Length; i++) DestroyOwned(ringMats[i]);
        }

        private void LateUpdate()
        {
            if (verifyForcedActive) return;
            if (liveDriver == null) ResolveDriver();
            TrySubscribe();
            SyncFromDriver(force: false);
            SyncPause();
            float dt = Time.deltaTime;
            if (!lastPaused) StepHeat(dt);
            ApplyVisuals();
        }

        /// <summary>Verifier / editor: force built + place at origin.</summary>
        public void ForceActivateForVerify(Vector3 shooterOrigin)
        {
            EnsureBuilt();
            verifyForcedActive = true;
            verifyOverrideOrigin = true;
            verifyOrigin = shooterOrigin;
            shooterWorld = shooterOrigin;
            SetPaused(false);
            SetStreak(0);
            for (int i = 0; i < 8; i++) StepTime(0.05f);
        }

        public void SetStreak(int nextStreak)
        {
            EnsureBuilt();
            streak = Mathf.Max(0, nextStreak);
            level = LevelForStreak(streak);
            targetHeat = HeatForLevel(level);
            // Rising tiers snap heat up faster (Web toast path); miss fades via StepHeat.
            if (targetHeat > heat)
                heat = Mathf.Lerp(heat, targetHeat, 0.55f);
        }

        public void ApplyMiss()
        {
            EnsureBuilt();
            streak = 0;
            level = 0;
            targetHeat = 0f;
            // Do not zero heat instantly — smooth extinguish like Web heat lerp (.85 fall rate).
        }

        public void ApplyReset()
        {
            EnsureBuilt();
            streak = 0;
            level = 0;
            heat = 0f;
            targetHeat = 0f;
            if (footEmbers != null) footEmbers.Clear(true);
            if (wristLeftPs != null) wristLeftPs.Clear(true);
            if (wristRightPs != null) wristRightPs.Clear(true);
            ApplyVisuals();
        }

        public void SetPaused(bool paused)
        {
            EnsureBuilt();
            lastPaused = paused;
            if (footEmbers == null) return;
            if (paused)
            {
                footEmbers.Pause(true);
                wristLeftPs.Pause(true);
                wristRightPs.Pause(true);
            }
            else
            {
                footEmbers.Play(true);
                wristLeftPs.Play(true);
                wristRightPs.Play(true);
            }
        }

        /// <summary>Editor / verify pump (also advances heat + emits).</summary>
        public void StepTime(float dt)
        {
            EnsureBuilt();
            if (lastPaused) { ApplyVisuals(); return; }
            StepHeat(dt);
            EmitAmbient(dt);
            ApplyVisuals();
        }

        public void EditorCapturePump(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                StepTime(1f / 30f);
                t += 1f / 30f;
            }
        }

        private void StepHeat(float dt)
        {
            float safe = Mathf.Clamp(dt, 0f, 0.1f);
            // Web tick: rise rate 2.6, fall rate 0.85
            float rate = targetHeat > heat ? 2.6f : 0.85f;
            heat += (targetHeat - heat) * Mathf.Clamp01(safe * rate);
            if (heat < 0.001f && targetHeat <= 0f) heat = 0f;
        }

        private void EmitAmbient(float dt)
        {
            if (heat < 0.02f || level <= 0) return;
            if (footEmbers == null) return;

            int emberCount = level == 1 ? 2 : (level == 2 ? 4 : 7);
            for (int i = 0; i < emberCount; i++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float r = 0.18f + 0.12f * level + UnityEngine.Random.Range(0f, 0.08f);
                Vector3 pos = shooterWorld + new Vector3(Mathf.Cos(a) * r, 0.02f + UnityEngine.Random.Range(0f, 0.04f), Mathf.Sin(a) * r);
                Color col = Color.Lerp(RingColors[Mathf.Clamp(level - 1, 0, 2)], Color.white, UnityEngine.Random.Range(0f, 0.35f));
                col.a = 0.75f + 0.2f * heat;
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = new Vector3(
                        (UnityEngine.Random.value - 0.5f) * 0.15f,
                        0.55f + 0.35f * level + UnityEngine.Random.value * 0.4f,
                        (UnityEngine.Random.value - 0.5f) * 0.15f),
                    startSize = 0.06f + 0.04f * level + UnityEngine.Random.value * 0.05f,
                    startLifetime = 0.35f + UnityEngine.Random.value * 0.35f,
                    startColor = col
                };
                footEmbers.Emit(ep, 1);
            }

            EmitWrist(wristLeftPs, -1);
            EmitWrist(wristRightPs, +1);
        }

        private void EmitWrist(ParticleSystem ps, int side)
        {
            if (ps == null || level <= 0) return;
            // Approximate shooting-hand / guide-hand wrists relative to shooter origin.
            float wristY = 1.15f + 0.06f * level;
            float wristX = side * (0.22f + 0.04f * level);
            float wristZ = 0.08f;
            Vector3 basePos = shooterWorld + new Vector3(wristX, wristY, wristZ);
            int n = level; // 1..3 sparks per pump
            for (int i = 0; i < n; i++)
            {
                Color c = level >= 3
                    ? new Color(1f, 0.95f, 0.7f, 0.9f)
                    : (level == 2 ? new Color(1f, 0.78f, 0.28f, 0.85f) : new Color(1f, 0.55f, 0.18f, 0.75f));
                var ep = new ParticleSystem.EmitParams
                {
                    position = basePos + new Vector3(
                        (UnityEngine.Random.value - 0.5f) * 0.06f,
                        (UnityEngine.Random.value - 0.5f) * 0.05f,
                        (UnityEngine.Random.value - 0.5f) * 0.06f),
                    velocity = new Vector3(
                        (UnityEngine.Random.value - 0.5f) * 0.12f,
                        0.15f + UnityEngine.Random.value * 0.25f,
                        (UnityEngine.Random.value - 0.5f) * 0.12f),
                    startSize = 0.035f + 0.02f * level,
                    startLifetime = 0.28f + UnityEngine.Random.value * 0.22f,
                    startColor = c
                };
                ps.Emit(ep, 1);
            }
        }

        private void ApplyVisuals()
        {
            if (!built || auraRoot == null) return;
            auraRoot.position = shooterWorld;

            float h = heat;
            bool show = h > 0.02f && (level > 0 || targetHeat > 0f || h > 0.02f);
            // Keep fading rings visible while heat drains after miss (level already 0).
            int visualLevel = level > 0 ? level : (h > 0.55f ? 3 : (h > 0.28f ? 2 : (h > 0.02f ? 1 : 0)));

            for (int i = 0; i < 3; i++)
            {
                bool on = show && visualLevel > i && h > 0.02f;
                if (flameRings[i] != null)
                    flameRings[i].gameObject.SetActive(on);
                if (!on || ringMats[i] == null) continue;

                float ringHeat = Mathf.Clamp01((h - i * 0.18f) / Mathf.Max(0.01f, 1f - i * 0.18f));
                float baseR = 0.32f + 0.14f * i;
                float scale = baseR * (0.85f + 0.55f * ringHeat) * (1f + 0.08f * Mathf.Sin(Time.realtimeSinceStartup * (3.2f + i) + i));
                // Keep Y thin so it reads as a floor ring.
                flameRings[i].localScale = new Vector3(scale, 1f, scale);
                flameRings[i].localPosition = new Vector3(0f, 0.018f + 0.012f * i, 0f);
                // Slow spin for life.
                flameRings[i].localRotation = Quaternion.Euler(0f, Time.realtimeSinceStartup * (28f + i * 12f) * (lastPaused ? 0f : 1f), 0f);

                Color c = RingColors[Mathf.Min(i, RingColors.Length - 1)];
                if (visualLevel >= 3 && i == 2) c = Color.Lerp(c, Color.white, 0.35f);
                c.a = Mathf.Clamp01(0.25f + 0.7f * ringHeat) * Mathf.Clamp01(h + 0.15f);
                ringMats[i].color = c;
                if (ringMats[i].HasProperty("_TintColor"))
                    ringMats[i].SetColor("_TintColor", c);
            }

            if (footPoint != null)
            {
                footPoint.enabled = show && h > 0.05f;
                footPoint.intensity = (0.4f + 0.55f * visualLevel) * h;
                footPoint.color = visualLevel >= 3
                    ? new Color(1f, 0.92f, 0.55f)
                    : (visualLevel == 2 ? new Color(1f, 0.72f, 0.28f) : new Color(1f, 0.45f, 0.12f));
                footPoint.range = 1.4f + 0.35f * visualLevel;
            }

            // Particle systems stay emitting via EmitAmbient; clear when fully off.
            if (!show)
            {
                if (footEmbers != null && footEmbers.particleCount > 0 && h <= 0.01f)
                    footEmbers.Clear(true);
            }
        }

        private void SyncFromDriver(bool force)
        {
            if (liveDriver == null) return;

            // PIT-03: dynamic shooter origin
            if (!verifyOverrideOrigin && liveDriver.Session != null)
            {
                var o = liveDriver.Session.CurrentShooterOrigin;
                shooterWorld = RackRushScenePresenter.ToVector3(o);
                // CourtPoint y may be 0 (floor); keep aura on floor plane.
                shooterWorld.y = 0f;
            }
            else if (verifyOverrideOrigin)
            {
                shooterWorld = verifyOrigin;
            }

            int next = liveDriver.HotHand != null ? liveDriver.HotHand.CurrentStreak : 0;
            if (liveDriver.Session != null && next <= 0)
            {
                // Fallback when HotHand not yet bumped but session streak exists.
                try { next = Math.Max(next, liveDriver.Session.CurrentStreak); }
                catch { /* ignore */ }
            }
            if (force || next != streak)
                SetStreak(next);
        }

        private void SyncPause()
        {
            if (liveDriver == null || verifyForcedActive) return;
            // PIT-02
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused)
                SetPaused(paused);
        }

        private void ResolveDriver()
        {
            if (liveDriver == null)
                liveDriver = GetComponent<TrainingGymRackRushDriver>()
                             ?? FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void TrySubscribe()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            if (subscribedSession != null && !ReferenceEquals(subscribedSession, liveDriver.Session))
                Unsubscribe();
            if (!noticeSubscribed)
            {
                liveDriver.Session.NoticePublished += HandleNotice;
                noticeSubscribed = true;
            }
            if (!snapshotSubscribed)
            {
                liveDriver.Session.SnapshotPublished += HandleSnapshot;
                snapshotSubscribed = true;
            }
            subscribedSession = liveDriver.Session;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null)
            {
                if (noticeSubscribed) subscribedSession.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) subscribedSession.SnapshotPublished -= HandleSnapshot;
            }
            else if (liveDriver != null && liveDriver.Session != null)
            {
                if (noticeSubscribed) liveDriver.Session.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) liveDriver.Session.SnapshotPublished -= HandleSnapshot;
            }
            noticeSubscribed = false;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            EnsureBuilt();
            if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                if (made)
                {
                    int s = liveDriver != null && liveDriver.HotHand != null
                        ? liveDriver.HotHand.CurrentStreak
                        : streak + 1;
                    if (s <= 0 && notice.points > 0) s = Math.Max(1, streak + 1);
                    SetStreak(s);
                }
                else
                {
                    ApplyMiss();
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ApplyReset();
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0) ApplyReset();
                lastRunId = snapshot.runId;
            }
        }

        private void EnsureBuilt()
        {
            if (built) return;

            auraRoot = new GameObject("GRK13_HotHandAura").transform;
            auraRoot.SetParent(transform, false);

            Shader addSh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            Shader unlit = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Sprites/Default");

            emberMat = new Material(addSh);
            ParticleSoftTextureUtil.BindSoftAdditive(emberMat);
            wristMat = new Material(addSh);
            ParticleSoftTextureUtil.BindSoftAdditive(wristMat);

            for (int i = 0; i < 3; i++)
            {
                var ringGo = new GameObject($"FootFlameRing_{i + 1}");
                ringGo.transform.SetParent(auraRoot, false);
                var mf = ringGo.AddComponent<MeshFilter>();
                mf.sharedMesh = BuildRingMesh(inner: 0.72f, outer: 1.00f, segments: 48);
                var mr = ringGo.AddComponent<MeshRenderer>();
                var mat = new Material(unlit);
                ParticleSoftTextureUtil.BindSoftAdditive(mat);
                mat.color = RingColors[i];
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", RingColors[i]);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", RingColors[i]);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                ringGo.SetActive(false);
                flameRings[i] = ringGo.transform;
                ringRenderers[i] = mr;
                ringMats[i] = mat;
            }

            footEmbers = CreateEmitter("FootEmbers", emberMat, gravity: -0.15f, max: 96);
            wristLeftPs = CreateEmitter("WristGlow_L", wristMat, gravity: -0.05f, max: 48);
            wristRightPs = CreateEmitter("WristGlow_R", wristMat, gravity: -0.05f, max: 48);

            var lightGo = new GameObject("FootHeatLight");
            lightGo.transform.SetParent(auraRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            footPoint = lightGo.AddComponent<Light>();
            footPoint.type = LightType.Point;
            footPoint.range = 1.6f;
            footPoint.intensity = 0f;
            footPoint.enabled = false;

            built = true;
        }

        private ParticleSystem CreateEmitter(string name, Material mat, float gravity, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(auraRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.startLifetime = 0.4f;
            main.startSize = 0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startColor = Color.white;

            var emission = ps.emission;
            emission.enabled = false; // manual Emit

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var colorOver = ps.colorOverLifetime;
            colorOver.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.55f),
                    new GradientColorKey(new Color(0.4f, 0.05f, 0f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.55f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOver.color = g;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }


        private static Mesh BuildRingMesh(float inner, float outer, int segments)
        {
            var mesh = new Mesh { name = "GRK13_FootRing" };
            int vcount = segments * 2;
            var verts = new Vector3[vcount];
            var norms = new Vector3[vcount];
            var uvs = new Vector2[vcount];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i] = new Vector3(c * outer, 0f, s * outer);
                verts[i + segments] = new Vector3(c * inner, 0f, s * inner);
                norms[i] = Vector3.up;
                norms[i + segments] = Vector3.up;
                uvs[i] = new Vector2(i / (float)segments, 1f);
                uvs[i + segments] = new Vector2(i / (float)segments, 0f);
                int i2 = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i;
                tris[t + 1] = i2;
                tris[t + 2] = i + segments;
                tris[t + 3] = i2;
                tris[t + 4] = i2 + segments;
                tris[t + 5] = i + segments;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyOwned(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
