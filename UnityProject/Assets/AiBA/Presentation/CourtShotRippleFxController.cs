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
    /// GRK-15 · Court scoring hot-zone imprint + make-ripple FX.
    /// Web: <c>src/presentation/motion-show.js</c> floor canvas ripples / heat
    /// (task cites <c>src/rendering/effects.js</c>; cosmic ground FX lives there,
    /// while every-make gold/cyan floor rings + streak heat are motion-show).
    /// Owns make-ripples, star shock rings, lingering imprints across flagship
    /// courts. Does NOT rewrite GRK-06 <see cref="ArenaBillboardAndBeamShowController"/>
    /// indoor/theater streak floor pulse / LED / beams (PIT-04 compose/gap-fill).
    /// Auto-mounts via RuntimeInitialize; binds NoticePublished without editing
    /// dirty RackRushSession / TrainingGymRackRushDriver.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CourtShotRippleFxController : MonoBehaviour
    {
        public enum RippleKind
        {
            Swish = 0,
            Deep5 = 1,
            Super10 = 2
        }

        public enum RipplePhase
        {
            Idle = 0,
            Blooming = 1,
            Lingering = 2
        }

        /// <summary>Web motion-show PULSE ≈ 0.85s for ordinary make ripples.</summary>
        public const float SwishPulseSeconds = 0.85f;

        /// <summary>Star shock for deep5 / super10 — shorter, brighter.</summary>
        public const float StarShockSeconds = 1.15f;

        /// <summary>Lingering imprint fade after last make (seconds).</summary>
        public const float ImprintLingerSeconds = 4.2f;

        /// <summary>Y above court for expanding ripples (above GRK-06 0.024).</summary>
        public const float RippleY = 0.031f;

        /// <summary>Y for soft imprint (below GRK-06 pulse to avoid fighting).</summary>
        public const float ImprintY = 0.017f;

        public const int MaxActiveRipples = 4;
        public const int MaxStarShocks = 2;

        private static readonly Color Gold = new Color(1.00f, 0.84f, 0.25f, 1f);
        private static readonly Color Emerald = new Color(0.24f, 0.92f, 0.52f, 1f);
        private static readonly Color CyanDeep = new Color(0.00f, 0.94f, 1.00f, 1f);
        private static readonly Color WhiteSoft = new Color(1f, 1f, 1f, 1f);

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;
        private bool built;
        private bool verifyForcedActive;

        private Transform fxRoot;
        private Material ringMat;
        private Material starMat;
        private Material imprintMat;
        private Texture2D ringTex;
        private Texture2D starTex;
        private Texture2D imprintTex;
        private Mesh ringMesh;

        private readonly RippleSlot[] ripples = new RippleSlot[MaxActiveRipples];
        private readonly StarSlot[] stars = new StarSlot[MaxStarShocks];
        private Transform imprintXf;
        private MeshRenderer imprintMr;
        private float imprintHeat;      // 0..1 smoothed
        private float imprintHeatTarget;
        private float imprintAge;
        private Vector3 imprintWorld = new Vector3(0f, ImprintY, -0.05f);
        private Vector3 shooterWorld = new Vector3(0f, 0f, -0.05f);
        private RipplePhase phase = RipplePhase.Idle;
        private float lastBloomStrength;
        private RippleKind lastKind = RippleKind.Swish;
        private int makeCount;

        private struct RippleSlot
        {
            public Transform xf;
            public MeshRenderer mr;
            public Material mat;
            public float age;
            public float life;
            public float maxRadius;
            public Color color;
            public bool active;
        }

        private struct StarSlot
        {
            public Transform xf;
            public MeshRenderer mr;
            public Material mat;
            public float age;
            public float life;
            public float maxRadius;
            public Color color;
            public bool active;
        }

        public bool IsBuilt => built;
        public bool IsActive => phase != RipplePhase.Idle || imprintHeat > 0.02f || AnyRippleActive() || AnyStarActive();
        public RipplePhase Phase => phase;
        public RippleKind LastKind => lastKind;
        public float ImprintHeat => imprintHeat;
        public float LastBloomStrength => lastBloomStrength;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsNoticeSubscribed => noticeSubscribed;
        public int ActiveRippleCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < ripples.Length; i++) if (ripples[i].active) n++;
                return n;
            }
        }
        public int ActiveStarCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < stars.Length; i++) if (stars[i].active) n++;
                return n;
            }
        }
        public Vector3 ShooterWorld => shooterWorld;
        public int MakeCount => makeCount;

        /// <summary>PIT-04: we never touch GRK-06 floor hot-zone GameObject.</summary>
        public static bool DoesNotOwnGrk06HotZone => true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<CourtShotRippleFxController>() != null) return;
            // PIT-04: coexist with ArenaBillboardAndBeamShowController — do not fight it.
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            driver.gameObject.AddComponent<CourtShotRippleFxController>();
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
            SyncPause();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            DestroyOwned(ringMat);
            DestroyOwned(starMat);
            DestroyOwned(imprintMat);
            DestroyOwned(ringTex);
            DestroyOwned(starTex);
            DestroyOwned(imprintTex);
            if (ringMesh != null) Destroy(ringMesh);
            for (int i = 0; i < ripples.Length; i++)
                if (ripples[i].mat != null && ripples[i].mat != ringMat) DestroyOwned(ripples[i].mat);
            for (int i = 0; i < stars.Length; i++)
                if (stars[i].mat != null && stars[i].mat != starMat) DestroyOwned(stars[i].mat);
        }

        private void LateUpdate()
        {
            if (verifyForcedActive) return;
            if (liveDriver == null) ResolveDriver();
            TrySubscribe();
            SyncPause();
            RefreshShooterOrigin();
            if (!lastPaused) StepInternal(Time.deltaTime);
            ApplyVisuals();
        }

        /// <summary>Verifier: build FX + keep LateUpdate from overwriting scripted frames.</summary>
        public void ForceActivateForVerify(Camera cam = null)
        {
            EnsureBuilt();
            verifyForcedActive = true;
            SetPaused(false);
            ResetFx();
            ApplyVisuals();
        }

        public void SetPaused(bool paused)
        {
            EnsureBuilt();
            lastPaused = paused;
        }

        public void ResetFx()
        {
            EnsureBuilt();
            phase = RipplePhase.Idle;
            lastBloomStrength = 0f;
            lastKind = RippleKind.Swish;
            imprintHeat = 0f;
            imprintHeatTarget = 0f;
            imprintAge = 0f;
            makeCount = 0;
            for (int i = 0; i < ripples.Length; i++) DeactivateRipple(i);
            for (int i = 0; i < stars.Length; i++) DeactivateStar(i);
            ApplyVisuals();
        }

        /// <summary>Clean swish / deep5 / midcourt-10 make under shooter feet.</summary>
        public void TriggerMake(Vector3 shooterWorldPos, RippleKind kind, int streakAfterMake = 1)
        {
            EnsureBuilt();
            shooterWorld = new Vector3(shooterWorldPos.x, 0f, shooterWorldPos.z);
            imprintWorld = new Vector3(shooterWorld.x, ImprintY, shooterWorld.z);
            lastKind = kind;
            makeCount++;
            phase = RipplePhase.Blooming;
            lastBloomStrength = kind == RippleKind.Super10 ? 1f : (kind == RippleKind.Deep5 ? 0.88f : 0.72f);

            Color primary = PrimaryColor(kind);
            Color secondary = kind == RippleKind.Swish ? Emerald : WhiteSoft;

            // Dual expanding energy rings (gold + emerald / cyan / white).
            SpawnRipple(shooterWorld, primary, SwishPulseSeconds, kind == RippleKind.Super10 ? 3.4f : 2.6f, 0f);
            SpawnRipple(shooterWorld, secondary, SwishPulseSeconds * 0.92f,
                kind == RippleKind.Super10 ? 2.8f : 2.1f, -0.12f);

            if (kind == RippleKind.Deep5 || kind == RippleKind.Super10)
            {
                SpawnStar(shooterWorld, primary, StarShockSeconds,
                    kind == RippleKind.Super10 ? 3.8f : 3.1f, 0f);
                // Second delayed star ring for jackpot punch.
                if (kind == RippleKind.Super10)
                    SpawnStar(shooterWorld, Gold, StarShockSeconds * 0.9f, 2.6f, -0.22f);
            }

            // Lingering hot-zone imprint — soft glow, accumulates with streak.
            float heatBump = kind == RippleKind.Super10 ? 0.55f
                : kind == RippleKind.Deep5 ? 0.42f
                : Mathf.Clamp01(0.18f + streakAfterMake * 0.08f);
            imprintHeatTarget = Mathf.Clamp01(imprintHeatTarget + heatBump);
            imprintHeat = Mathf.Max(imprintHeat, imprintHeatTarget * 0.65f);
            imprintAge = 0f;
            ApplyVisuals();
        }

        public void TriggerMiss()
        {
            EnsureBuilt();
            imprintHeatTarget = 0f;
            // Do not hard-kill active bloom; let rings finish. Heat fades in StepInternal.
            if (!AnyRippleActive() && !AnyStarActive())
                phase = imprintHeat > 0.02f ? RipplePhase.Lingering : RipplePhase.Idle;
            ApplyVisuals();
        }

        /// <summary>Map notice points → ripple kind (5 = color/deep, ≥10 = midcourt).</summary>
        public static RippleKind ClassifyMake(int points)
        {
            if (points >= 10) return RippleKind.Super10;
            if (points == 5) return RippleKind.Deep5;
            return RippleKind.Swish;
        }

        public void StepTime(float dt)
        {
            if (lastPaused || dt <= 0f) return;
            StepInternal(dt);
            ApplyVisuals();
        }

        private void StepInternal(float dt)
        {
            EnsureBuilt();
            bool anyBloom = false;

            for (int i = 0; i < ripples.Length; i++)
            {
                if (!ripples[i].active) continue;
                ripples[i].age += dt;
                if (ripples[i].age >= ripples[i].life)
                {
                    DeactivateRipple(i);
                    continue;
                }
                anyBloom = true;
            }

            for (int i = 0; i < stars.Length; i++)
            {
                if (!stars[i].active) continue;
                stars[i].age += dt;
                if (stars[i].age >= stars[i].life)
                {
                    DeactivateStar(i);
                    continue;
                }
                anyBloom = true;
            }

            // Smooth heat toward target; after linger window without makes, decay to 0.
            imprintAge += dt;
            if (imprintHeatTarget > 0.01f && imprintAge > ImprintLingerSeconds)
                imprintHeatTarget = Mathf.MoveTowards(imprintHeatTarget, 0f, dt * 0.35f);

            float heatRate = imprintHeatTarget > imprintHeat ? 3.0f : 1.6f;
            imprintHeat += (imprintHeatTarget - imprintHeat) * (1f - Mathf.Exp(-heatRate * dt));
            if (imprintHeat < 0.005f) imprintHeat = 0f;

            lastBloomStrength = Mathf.MoveTowards(lastBloomStrength, anyBloom ? lastBloomStrength : 0f, dt * 1.4f);

            if (anyBloom) phase = RipplePhase.Blooming;
            else if (imprintHeat > 0.02f) phase = RipplePhase.Lingering;
            else phase = RipplePhase.Idle;
        }

        private void ApplyVisuals()
        {
            EnsureBuilt();

            for (int i = 0; i < ripples.Length; i++)
            {
                ref var r = ref ripples[i];
                if (!r.active || r.xf == null || r.mat == null) continue;
                float u = Mathf.Clamp01(r.age / Mathf.Max(0.01f, r.life));
                float ease = 1f - Mathf.Pow(1f - u, 2.2f); // outExpo-ish
                float radius = Mathf.Lerp(0.25f, r.maxRadius, ease);
                float alpha = 0.42f * Mathf.Pow(1f - u, 1.4f);
                r.xf.position = new Vector3(r.xf.position.x, RippleY, r.xf.position.z);
                r.xf.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                Color c = r.color;
                c.a = Mathf.Clamp01(alpha);
                SetMatColor(r.mat, c);
                if (r.mr != null) r.mr.enabled = alpha > 0.01f;
            }

            for (int i = 0; i < stars.Length; i++)
            {
                ref var s = ref stars[i];
                if (!s.active || s.xf == null || s.mat == null) continue;
                float u = Mathf.Clamp01(s.age / Mathf.Max(0.01f, s.life));
                float ease = 1f - Mathf.Pow(1f - u, 2.4f);
                float radius = Mathf.Lerp(0.4f, s.maxRadius, ease);
                float alpha = 0.58f * Mathf.Pow(1f - u, 1.25f);
                float spin = s.age * 55f;
                s.xf.position = new Vector3(s.xf.position.x, RippleY + 0.004f, s.xf.position.z);
                s.xf.rotation = Quaternion.Euler(90f, spin, 0f);
                s.xf.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                Color c = s.color;
                c.a = Mathf.Clamp01(alpha);
                SetMatColor(s.mat, c);
                if (s.mr != null) s.mr.enabled = alpha > 0.01f;
            }

            if (imprintXf != null && imprintMat != null)
            {
                bool show = imprintHeat > 0.015f;
                imprintXf.gameObject.SetActive(show);
                if (show)
                {
                    imprintXf.position = imprintWorld;
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3.2f);
                    float scale = (1.1f + imprintHeat * 1.6f) * pulse;
                    imprintXf.localScale = new Vector3(scale, scale, 1f);
                    imprintXf.rotation = Quaternion.Euler(90f, Time.unscaledTime * 12f, 0f);
                    Color ic = Color.Lerp(Emerald, Gold, Mathf.Clamp01(imprintHeat));
                    if (lastKind == RippleKind.Deep5) ic = Color.Lerp(CyanDeep, Emerald, 0.35f);
                    else if (lastKind == RippleKind.Super10) ic = Gold;
                    ic.a = Mathf.Clamp01(0.12f + imprintHeat * 0.38f);
                    SetMatColor(imprintMat, ic);
                }
            }
        }

        private void SpawnRipple(Vector3 world, Color color, float life, float maxRadius, float ageOffset)
        {
            int idx = -1;
            float oldest = -1f;
            for (int i = 0; i < ripples.Length; i++)
            {
                if (!ripples[i].active) { idx = i; break; }
                if (ripples[i].age > oldest) { oldest = ripples[i].age; idx = i; }
            }
            if (idx < 0) return;

            ref var r = ref ripples[idx];
            if (r.xf == null) return;
            r.active = true;
            r.age = ageOffset;
            r.life = life;
            r.maxRadius = maxRadius;
            r.color = color;
            r.xf.position = new Vector3(world.x, RippleY, world.z);
            r.xf.rotation = Quaternion.Euler(90f, 0f, 0f);
            r.xf.localScale = new Vector3(0.4f, 0.4f, 1f);
            r.xf.gameObject.SetActive(true);
            if (r.mr != null) r.mr.enabled = true;
        }

        private void SpawnStar(Vector3 world, Color color, float life, float maxRadius, float ageOffset)
        {
            int idx = -1;
            float oldest = -1f;
            for (int i = 0; i < stars.Length; i++)
            {
                if (!stars[i].active) { idx = i; break; }
                if (stars[i].age > oldest) { oldest = stars[i].age; idx = i; }
            }
            if (idx < 0) return;

            ref var s = ref stars[idx];
            if (s.xf == null) return;
            s.active = true;
            s.age = ageOffset;
            s.life = life;
            s.maxRadius = maxRadius;
            s.color = color;
            s.xf.position = new Vector3(world.x, RippleY + 0.004f, world.z);
            s.xf.rotation = Quaternion.Euler(90f, 0f, 0f);
            s.xf.localScale = new Vector3(0.6f, 0.6f, 1f);
            s.xf.gameObject.SetActive(true);
            if (s.mr != null) s.mr.enabled = true;
        }

        private void DeactivateRipple(int i)
        {
            ripples[i].active = false;
            ripples[i].age = 0f;
            if (ripples[i].xf != null) ripples[i].xf.gameObject.SetActive(false);
        }

        private void DeactivateStar(int i)
        {
            stars[i].active = false;
            stars[i].age = 0f;
            if (stars[i].xf != null) stars[i].xf.gameObject.SetActive(false);
        }

        private bool AnyRippleActive()
        {
            for (int i = 0; i < ripples.Length; i++) if (ripples[i].active) return true;
            return false;
        }

        private bool AnyStarActive()
        {
            for (int i = 0; i < stars.Length; i++) if (stars[i].active) return true;
            return false;
        }

        private static Color PrimaryColor(RippleKind kind)
        {
            switch (kind)
            {
                case RippleKind.Deep5: return CyanDeep;
                case RippleKind.Super10: return Gold;
                default: return Gold;
            }
        }

        private void EnsureBuilt()
        {
            if (built) return;

            fxRoot = new GameObject("GRK15_CourtShotRippleFx").transform;
            fxRoot.SetParent(transform, false);

            Shader addSh = Shader.Find("Legacy Shaders/Particles/Additive")
                            ?? Shader.Find("Particles/Additive")
                            ?? Shader.Find("Sprites/Default");

            ringTex = BuildRingTexture(128);
            starTex = BuildStarTexture(128);
            imprintTex = BuildImprintTexture(128);
            ringMesh = BuildRingMesh(0.72f, 1.00f, 48);

            ringMat = new Material(addSh);
            ringMat.mainTexture = ringTex;
            SetMatColor(ringMat, Gold);

            starMat = new Material(addSh);
            starMat.mainTexture = starTex;
            SetMatColor(starMat, Gold);

            imprintMat = new Material(addSh);
            imprintMat.mainTexture = imprintTex;
            SetMatColor(imprintMat, Emerald);

            for (int i = 0; i < ripples.Length; i++)
            {
                var go = new GameObject($"GRK15_MakeRipple_{i}");
                go.transform.SetParent(fxRoot, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = ringMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = new Material(ringMat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                ripples[i] = new RippleSlot { xf = go.transform, mr = mr, mat = mat };
            }

            for (int i = 0; i < stars.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"GRK15_StarShock_{i}";
                go.transform.SetParent(fxRoot, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(starMat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                stars[i] = new StarSlot { xf = go.transform, mr = mr, mat = mat };
            }

            var imprintGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            imprintGo.name = "GRK15_HotZoneImprint";
            imprintGo.transform.SetParent(fxRoot, false);
            imprintGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            imprintGo.transform.position = imprintWorld;
            var imprintCol = imprintGo.GetComponent<Collider>();
            if (imprintCol != null) Destroy(imprintCol);
            imprintMr = imprintGo.GetComponent<MeshRenderer>();
            imprintMr.sharedMaterial = imprintMat;
            imprintMr.shadowCastingMode = ShadowCastingMode.Off;
            imprintMr.receiveShadows = false;
            imprintXf = imprintGo.transform;
            imprintGo.SetActive(false);

            built = true;
        }

        private void RefreshShooterOrigin()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            var o = liveDriver.Session.CurrentShooterOrigin;
            shooterWorld = new Vector3((float)o.x, 0f, (float)o.z);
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
            if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                RefreshShooterOrigin();
                Vector3 pos = shooterWorld;
                // Prefer ball landing XZ if available; still anchor imprint under shooter (task).
                if (Math.Abs(notice.ballPosition.x) > 1e-4 || Math.Abs(notice.ballPosition.z) > 1e-4)
                {
                    // Keep imprint under feet; ripples also under feet per GRK-15 brief.
                    pos = shooterWorld;
                }

                if (made)
                {
                    int streak = 1;
                    if (liveDriver != null && liveDriver.HotHand != null)
                        streak = Math.Max(1, liveDriver.HotHand.CurrentStreak);
                    TriggerMake(pos, ClassifyMake(notice.points), streak);
                }
                else
                {
                    TriggerMiss();
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ResetFx();
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0) ResetFx();
                lastRunId = snapshot.runId;
            }
        }

        private void SyncPause()
        {
            if (liveDriver == null) return;
            // PIT-02: never use Time.timeScale
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) lastPaused = paused;
        }

        private static void SetMatColor(Material mat, Color c)
        {
            if (mat == null) return;
            mat.color = c;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static Mesh BuildRingMesh(float inner, float outer, int segments)
        {
            var mesh = new Mesh { name = "GRK15_RingMesh" };
            int vCount = segments * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * inner, sa * inner, 0f);
                verts[i * 2 + 1] = new Vector3(ca * outer, sa * outer, 0f);
                uvs[i * 2] = new Vector2(0.35f, 0.5f);
                uvs[i * 2 + 1] = new Vector2(0.95f, 0.5f);
                int ni = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = i * 2 + 1;
                tris[t + 2] = ni * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = ni * 2 + 1;
                tris[t + 5] = ni * 2;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "GRK15_RingTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float cx = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx, dy = (y - cx) / cx;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // Soft annular band ~0.72..1.0
                float band = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.12f, 2f));
                float a = Mathf.Clamp01(band);
                // PIT-01: Color32 bytes
                byte b = (byte)Mathf.RoundToInt(a * 255f);
                tex.SetPixel(x, y, new Color32(255, 255, 255, b));
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "GRK15_StarTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float cx = (size - 1) * 0.5f;
            const int points = 5;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx, dy = (y - cx) / cx;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                // 5-point star radius modulation
                float star = Mathf.Cos(points * ang) * 0.5f + 0.5f;
                float outer = 0.55f + 0.40f * star;
                float inner = outer * 0.72f;
                float edge = Mathf.Exp(-Mathf.Pow((r - (inner + outer) * 0.5f) / 0.10f, 2f));
                float core = Mathf.Exp(-Mathf.Pow(r / 0.22f, 2f)) * 0.35f;
                float a = Mathf.Clamp01(edge * 1.15f + core);
                if (r > outer + 0.08f) a = 0f;
                byte b = (byte)Mathf.RoundToInt(a * 255f);
                tex.SetPixel(x, y, new Color32(255, 255, 255, b));
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildImprintTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "GRK15_ImprintTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float cx = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx, dy = (y - cx) / cx;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(Mathf.Exp(-Mathf.Pow(r / 0.72f, 2f)) * (1f - Mathf.SmoothStep(0.75f, 1.05f, r)));
                // Soft hot-spot ring hint
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.55f) / 0.14f, 2f)) * 0.45f;
                a = Mathf.Clamp01(a * 0.85f + ring);
                byte b = (byte)Mathf.RoundToInt(a * 255f);
                tex.SetPixel(x, y, new Color32(255, 255, 255, b));
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
