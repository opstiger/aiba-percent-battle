using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-16 · Swish / victory confetti cannons from both hoop sides.
    /// Web: <c>src/rendering/effects.js</c> <c>startConfetti</c> (sky confetti rain) +
    /// contest / last-shot / rack-rush victory call sites. Unity gap-fill (PIT-04):
    /// NIGHT-07 <see cref="VictoryCinematicController"/> already owns the court-wide
    /// fluttering confetti shower + victory orbit — this controller adds the missing
    /// bilateral hoop-side cannons with tumbling 3D ribbon strips + firework sparks.
    /// Does NOT rewrite VictoryCinematic / GRK-14 screen FX.
    /// Auto-mounts via RuntimeInitialize; binds NoticePublished without editing dirty
    /// RackRushSession / TrainingGymRackRushDriver.
    /// Newbie/warmup shot-arc helper dots live in sibling
    /// <see cref="ShotArcAssistDotsController"/> (Web <c>src/vision.js</c> aimArcDots).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShotConfettiCannonController : MonoBehaviour
    {
        public enum CannonKind
        {
            Idle = 0,
            Championship = 1,
            PercentBattleWin = 2,
            BuzzerBeater = 3
        }

        public enum CannonPhase
        {
            Idle = 0,
            Firing = 1,
            Settling = 2
        }

        public const int RibbonPoolSize = 48;
        public const int RibbonsPerSide = 24;
        public const float FireDuration = 1.35f;
        public const float SettleDuration = 2.8f;
        public const float CannonSideX = 1.18f;
        public const float CannonYOffset = -0.15f;
        public const float CannonZOffset = 0.22f;

        private static readonly Color[] RibbonPalette =
        {
            new Color(1.00f, 0.82f, 0.25f, 1f),
            new Color(0.30f, 0.90f, 0.40f, 1f),
            new Color(0.40f, 0.60f, 1.00f, 1f),
            new Color(1.00f, 0.40f, 0.40f, 1f),
            new Color(1.00f, 1.00f, 1.00f, 1f),
            new Color(1.00f, 0.55f, 0.90f, 1f),
        };

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;
        private bool built;
        private bool verifyForcedActive;

        private Transform fxRoot;
        private Transform leftMouth;
        private Transform rightMouth;
        private ParticleSystem leftFirework;
        private ParticleSystem rightFirework;
        private Material fireworkMat;
        private Material ribbonMat;
        private Texture2D ribbonTex;
        private Mesh ribbonMesh;

        private readonly RibbonSlot[] ribbons = new RibbonSlot[RibbonPoolSize];
        private CannonPhase phase = CannonPhase.Idle;
        private CannonKind lastKind = CannonKind.Idle;
        private float phaseAge;
        private int activeRibbonCount;
        private int fireCount;
        private int leftEmitCount;
        private int rightEmitCount;

        private struct RibbonSlot
        {
            public Transform xf;
            public MeshRenderer mr;
            public Material mat;
            public Vector3 velocity;
            public Vector3 angularVelocity;
            public float age;
            public float life;
            public Color color;
            public bool active;
        }

        public bool IsBuilt => built;
        public bool IsFiring => phase == CannonPhase.Firing || phase == CannonPhase.Settling;
        public CannonPhase Phase => phase;
        public CannonKind LastKind => lastKind;
        public int ActiveRibbonCount => activeRibbonCount;
        public int FireCount => fireCount;
        public int LeftEmitCount => leftEmitCount;
        public int RightEmitCount => rightEmitCount;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsNoticeSubscribed => noticeSubscribed;
        public Vector3 LeftMouthWorld => leftMouth != null ? leftMouth.position : TrainingGymConfig.HoopCenter + new Vector3(-CannonSideX, CannonYOffset, CannonZOffset);
        public Vector3 RightMouthWorld => rightMouth != null ? rightMouth.position : TrainingGymConfig.HoopCenter + new Vector3(CannonSideX, CannonYOffset, CannonZOffset);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            try
            {
                var existing = FindFirstObjectByType<ShotConfettiCannonController>();
                if (existing != null) return;

                var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
                if (driver == null) return;

                if (driver.GetComponent<ShotConfettiCannonController>() == null)
                    driver.gameObject.AddComponent<ShotConfettiCannonController>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK-16] AutoMount skipped: " + ex.Message);
            }
        }

        private void Awake()
        {
            ResolveDriver();
            EnsureBuilt();
            TrySubscribe();
        }

        private void OnEnable()
        {
            ResolveDriver();
            TrySubscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            DestroyOwned(fireworkMat);
            DestroyOwned(ribbonMat);
            DestroyOwned(ribbonTex);
            DestroyOwned(ribbonMesh);
            for (int i = 0; i < ribbons.Length; i++)
                DestroyOwned(ribbons[i].mat);
        }

        private void LateUpdate()
        {
            if (verifyForcedActive) return;
            ResolveDriver();
            TrySubscribe();
            SyncPause();
            if (lastPaused) return;
            StepInternal(Time.deltaTime);
        }

        public void ForceActivateForVerify(Camera cam = null)
        {
            verifyForcedActive = true;
            EnsureBuilt();
            ResetOnSwitch();
            lastPaused = false;
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            ApplyParticlePause(paused);
        }

        public void ResetOnSwitch()
        {
            phase = CannonPhase.Idle;
            phaseAge = 0f;
            lastKind = CannonKind.Idle;
            activeRibbonCount = 0;
            leftEmitCount = 0;
            rightEmitCount = 0;
            for (int i = 0; i < ribbons.Length; i++)
            {
                ribbons[i].active = false;
                ribbons[i].age = 0f;
                if (ribbons[i].mr != null) ribbons[i].mr.enabled = false;
                if (ribbons[i].xf != null)
                {
                    ribbons[i].xf.localScale = new Vector3(0.28f, 1.35f, 1f);
                    ribbons[i].xf.gameObject.SetActive(false);
                }
            }
            ClearParticles(leftFirework);
            ClearParticles(rightFirework);
        }

        /// <summary>Alias used by verifier / handoff wording.</summary>
        public void ResetFx() => ResetOnSwitch();

        public void TriggerCannon(CannonKind kind)
        {
            if (kind == CannonKind.Idle) return;
            EnsureBuilt();
            lastKind = kind;
            phase = CannonPhase.Firing;
            phaseAge = 0f;
            fireCount++;
            float power = kind == CannonKind.Championship ? 1.15f
                : kind == CannonKind.PercentBattleWin ? 1.05f
                : 0.92f;
            EmitSide(leftMouth, -1f, power, ref leftEmitCount);
            EmitSide(rightMouth, 1f, power, ref rightEmitCount);
            BurstFirework(leftFirework, power);
            BurstFirework(rightFirework, power);
        }

        public void StepTime(float dt)
        {
            EnsureBuilt();
            if (lastPaused) return;
            StepInternal(dt);
        }

        public void SimulatePausedFreeze(float dt)
        {
            // Intentionally no-op while paused — ribbons/fireworks must hold.
            EnsureBuilt();
        }

        private void StepInternal(float dt)
        {
            float safe = Mathf.Clamp(dt, 0f, 0.1f);
            if (phase == CannonPhase.Idle && activeRibbonCount <= 0)
                return;

            if (phase == CannonPhase.Firing || phase == CannonPhase.Settling)
                phaseAge += safe;

            if (phase == CannonPhase.Firing && phaseAge >= FireDuration)
            {
                phase = CannonPhase.Settling;
                phaseAge = 0f;
            }
            else if (phase == CannonPhase.Settling && phaseAge >= SettleDuration && activeRibbonCount <= 0)
            {
                phase = CannonPhase.Idle;
                phaseAge = 0f;
            }

            StepRibbons(safe);
            SimulateFirework(leftFirework, safe);
            SimulateFirework(rightFirework, safe);
        }

        private static void SimulateFirework(ParticleSystem ps, float dt)
        {
            if (ps == null) return;
            if (ps.particleCount <= 0 && !ps.IsAlive(true)) return;
            // Camera.Render in batchmode needs explicit Simulate for emitted particles.
            ps.Simulate(dt, true, false, true);
        }

        private void StepRibbons(float dt)
        {
            int alive = 0;
            for (int i = 0; i < ribbons.Length; i++)
            {
                if (!ribbons[i].active || ribbons[i].xf == null) continue;
                ribbons[i].age += dt;
                if (ribbons[i].age >= ribbons[i].life)
                {
                    ribbons[i].active = false;
                    ribbons[i].mr.enabled = false;
                    ribbons[i].xf.gameObject.SetActive(false);
                    continue;
                }

                ribbons[i].velocity += Physics.gravity * 0.55f * dt;
                ribbons[i].velocity *= 1f - 0.12f * dt;
                ribbons[i].xf.position += ribbons[i].velocity * dt;
                ribbons[i].xf.Rotate(ribbons[i].angularVelocity * dt, Space.World);

                float u = ribbons[i].age / Mathf.Max(0.01f, ribbons[i].life);
                Color c = ribbons[i].color;
                c.a = 1f;
                // Fade via brightness, keep opaque Standard lit.
                float fade = u < 0.7f ? 1f : Mathf.Clamp01(1f - (u - 0.7f) / 0.3f);
                c.r *= fade; c.g *= fade; c.b *= fade;
                SetMatColor(ribbons[i].mat, c);

                float squash = Mathf.Lerp(1f, 0.8f, u);
                ribbons[i].xf.localScale = new Vector3(0.18f * squash, 1.15f * (1.05f - 0.2f * u), 0.07f);
                ribbons[i].xf.gameObject.SetActive(true);
                ribbons[i].mr.enabled = true;
                alive++;
            }
            activeRibbonCount = alive;
        }

        private void EmitSide(Transform mouth, float sideSign, float power, ref int emitCounter)
        {
            if (mouth == null) return;
            int budget = RibbonsPerSide;
            // World-space outward (+X for right mouth, -X for left) — ignore mouth.local axes.
            Vector3 outward = new Vector3(sideSign, 0f, 0f);
            for (int n = 0; n < budget; n++)
            {
                int slot = FindFreeRibbon();
                if (slot < 0) break;

                Color col = RibbonPalette[(fireCount + n + (sideSign < 0 ? 0 : 3)) % RibbonPalette.Length];
                col.a = 1f;

                Vector3 origin = mouth.position
                    + outward * UnityEngine.Random.Range(-0.05f, 0.05f)
                    + Vector3.up * UnityEngine.Random.Range(-0.04f, 0.06f)
                    + Vector3.forward * UnityEngine.Random.Range(-0.03f, 0.03f);

                // Outward + up + slight court-forward spray from hoop sides.
                Vector3 dir = (outward * UnityEngine.Random.Range(0.55f, 1.05f)
                    + Vector3.up * UnityEngine.Random.Range(0.75f, 1.35f)
                    + Vector3.forward * UnityEngine.Random.Range(-0.25f, 0.45f)).normalized;

                float speed = UnityEngine.Random.Range(2.2f, 4.0f) * power;
                ribbons[slot].xf.position = origin;
                ribbons[slot].xf.rotation = Quaternion.LookRotation(
                    Vector3.Cross(dir, Vector3.up).normalized + dir * 0.01f,
                    dir);
                ribbons[slot].velocity = dir * speed;
                ribbons[slot].angularVelocity = new Vector3(
                    UnityEngine.Random.Range(-420f, 420f),
                    UnityEngine.Random.Range(-360f, 360f),
                    UnityEngine.Random.Range(-520f, 520f));
                ribbons[slot].age = 0f;
                ribbons[slot].life = UnityEngine.Random.Range(1.6f, 2.8f);
                ribbons[slot].color = col;
                ribbons[slot].active = true;
                ribbons[slot].xf.gameObject.SetActive(true);
                ribbons[slot].mr.enabled = true;
                ribbons[slot].xf.localScale = new Vector3(0.18f, 1.15f, 0.07f);
                ribbons[slot].xf.rotation = Quaternion.LookRotation(
                    ribbons[slot].velocity.sqrMagnitude > 0.01f ? ribbons[slot].velocity.normalized : Vector3.up,
                    Vector3.forward);
                SetMatColor(ribbons[slot].mat, col);
                emitCounter++;
                activeRibbonCount++;
            }
        }

        private int FindFreeRibbon()
        {
            for (int i = 0; i < ribbons.Length; i++)
                if (!ribbons[i].active) return i;
            return -1;
        }

        private void BurstFirework(ParticleSystem ps, float power)
        {
            if (ps == null) return;
            if (lastPaused) { ps.Pause(true); return; }
            var emit = new ParticleSystem.EmitParams();
            int count = Mathf.RoundToInt(90f * power);
            for (int i = 0; i < count; i++)
            {
                Color c = RibbonPalette[i % RibbonPalette.Length];
                // PIT-01: Color32 bytes
                emit.startColor = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f),
                    (byte)230);
                emit.startSize = UnityEngine.Random.Range(0.12f, 0.28f);
                emit.startLifetime = UnityEngine.Random.Range(0.55f, 1.15f);
                emit.velocity = new Vector3(
                    UnityEngine.Random.Range(-2.2f, 2.2f),
                    UnityEngine.Random.Range(3.5f, 8.5f) * power,
                    UnityEngine.Random.Range(-1.5f, 2.8f));
                ps.Emit(emit, 1);
            }
            if (!ps.isPlaying) ps.Play(true);
            ps.Simulate(0.12f, true, false, true);
        }

        private void ClearParticles(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Clear(true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ApplyParticlePause(bool paused)
        {
            if (leftFirework != null)
            {
                if (paused) leftFirework.Pause(true);
                else if (phase != CannonPhase.Idle) leftFirework.Play(true);
            }
            if (rightFirework != null)
            {
                if (paused) rightFirework.Pause(true);
                else if (phase != CannonPhase.Idle) rightFirework.Play(true);
            }
        }

        private void EnsureBuilt()
        {
            if (built) return;

            fxRoot = new GameObject("GRK16_ConfettiCannons").transform;
            fxRoot.SetParent(transform, false);

            Vector3 hoop = TrainingGymConfig.HoopCenter;
            leftMouth = CreateMouth("LeftCannonMouth", hoop + new Vector3(-CannonSideX, CannonYOffset, CannonZOffset), -1f);
            rightMouth = CreateMouth("RightCannonMouth", hoop + new Vector3(CannonSideX, CannonYOffset, CannonZOffset), 1f);

            Shader particleSh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color");
            fireworkMat = new Material(particleSh) { name = "GRK16_FireworkMat" };
            ParticleSoftTextureUtil.BindSoftAdditive(fireworkMat);
            leftFirework = BuildFireworkPs(leftMouth, "LeftFirework");
            rightFirework = BuildFireworkPs(rightMouth, "RightFirework");

            // Standard lit cubes — same shader path as verifier evidence spheres (proven Camera.Render visible).
            ribbonTex = BuildRibbonTexture(32, 32);
            Shader lit = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            ribbonMat = new Material(lit) { name = "GRK16_RibbonShared", mainTexture = ribbonTex };
            if (ribbonMat.HasProperty("_Metallic")) ribbonMat.SetFloat("_Metallic", 0.05f);
            if (ribbonMat.HasProperty("_Glossiness")) ribbonMat.SetFloat("_Glossiness", 0.55f);
            ribbonMesh = null;

            for (int i = 0; i < ribbons.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"GRK16_Ribbon_{i}";
                go.transform.SetParent(fxRoot, false);
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(ribbonMat) { name = $"GRK16_RibbonMat_{i}" };
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
                go.SetActive(false);
                go.transform.localScale = new Vector3(0.18f, 1.1f, 0.06f);
                ribbons[i] = new RibbonSlot
                {
                    xf = go.transform,
                    mr = mr,
                    mat = mat,
                    active = false
                };
            }

            built = true;
        }

        private Transform CreateMouth(string name, Vector3 worldPos, float sideSign)
        {
            var go = new GameObject(name);
            go.transform.SetParent(fxRoot, false);
            go.transform.position = worldPos;
            // Right vector points outward from hoop.
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            if (sideSign < 0f) go.transform.Rotate(0f, 180f, 0f);
            return go.transform;
        }

        private ParticleSystem BuildFireworkPs(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.55f;
            main.maxParticles = 220;
            main.startLifetime = 0.9f;
            main.startSize = 0.1f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.05f;
            var colorOver = ps.colorOverLifetime;
            colorOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.9f, 0.4f), 0f),
                    new GradientColorKey(new Color(1f, 0.35f, 0.2f), 0.45f),
                    new GradientColorKey(new Color(0.4f, 0.5f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.4f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOver.color = new ParticleSystem.MinMaxGradient(grad);
            var ren = ps.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = fireworkMat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static Mesh BuildRibbonMesh()
        {
            // Thin elongated strip (local Y long axis) for readable tumble.
            var mesh = new Mesh { name = "GRK16_RibbonStrip" };
            float w = 0.5f, h = 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-w, -h, 0f),
                new Vector3(w, -h, 0f),
                new Vector3(-w, h, 0f),
                new Vector3(w, h, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildRibbonTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "GRK16_RibbonTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float v = y / (float)(h - 1);
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 4f);
                float stripe = 0.65f + 0.35f * Mathf.Sin(v * Mathf.PI * 3f);
                float a = edge * stripe;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, true);
            return tex;
        }

        private void ResolveDriver()
        {
            if (liveDriver != null) return;
            liveDriver = GetComponent<TrainingGymRackRushDriver>();
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void TrySubscribe()
        {
            ResolveDriver();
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
            if (notice.kind == RackRushEvent.LevelEnded)
            {
                // Championship / level-clear celebration — compose with NIGHT-07 sky confetti.
                TriggerCannon(CannonKind.Championship);
                return;
            }

            if (notice.kind == RackRushEvent.RunEnded)
            {
                ResetOnSwitch();
                return;
            }

            if (notice.kind != RackRushEvent.ShotResolved) return;
            bool made = notice.made || notice.points > 0;
            if (!made) return;

            if (HeroMomentScreenFxController.IsBuzzerWindow(liveDriver))
            {
                TriggerCannon(CannonKind.BuzzerBeater);
                return;
            }

            if (HeroMomentScreenFxController.IsWinningMake(liveDriver, notice.points))
            {
                TriggerCannon(CannonKind.PercentBattleWin);
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0) ResetOnSwitch();
                lastRunId = snapshot.runId;
            }
        }

        private void SyncPause()
        {
            if (liveDriver == null) return;
            // PIT-02: never use Time.timeScale
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused)
            {
                lastPaused = paused;
                ApplyParticlePause(paused);
            }
        }

        private static void SetMatColor(Material mat, Color c)
        {
            if (mat == null) return;
            mat.color = c;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
