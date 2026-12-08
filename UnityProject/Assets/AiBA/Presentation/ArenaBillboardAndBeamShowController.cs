using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-06 · Exclusive NBA (<c>indoor</c>) &amp; retro (<c>theater90s</c>) arena light-show
    /// controller that fills gaps left by <see cref="ArenaShowFeedbackController"/> (NIGHT-01):
    /// ceiling beam sweep, VIP neon flicker, stands LED scrolling text waves
    /// (<c>SWISH!</c> / <c>ON FIRE!</c> / <c>3PT KING</c>), and floor hot-zone pulse on streak.
    /// Auto-mounts via RuntimeInitialize; does not edit dirty shared files.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaBillboardAndBeamShowController : MonoBehaviour
    {
        public const string ScrollSwish = "SWISH!";
        public const string ScrollOnFire = "ON FIRE!";
        public const string ScrollThreePtKing = "3PT KING";

        private struct BeamRig
        {
            public Light spot;
            public Transform shaft;
            public float baseYaw;
            public float phase;
            public float baseIntensity;
        }

        private struct NeonStrip
        {
            public Renderer renderer;
            public Material mat;
            public Color baseColor;
            public float phase;
        }

        private struct LedBoard
        {
            public Transform root;
            public Renderer renderer;
            public Material mat;
            public Texture2D tex;
            public float scrollPhase;
        }

        private readonly List<BeamRig> beams = new List<BeamRig>(6);
        private readonly List<NeonStrip> vipNeons = new List<NeonStrip>(12);
        private readonly List<LedBoard> ledBoards = new List<LedBoard>(4);

        private GameObject showRoot;
        private GameObject floorHotZone;
        private Material floorHotMat;
        private Texture2D floorHotTex;
        private Texture2D scrollAtlas;

        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private bool noticeSubscribed;
        private RackRushSession subscribedSession;

        private bool isBound;
        private bool isTheater;
        private bool isPaused;
        private bool venueEligible;
        private float showTimer;
        private float showDuration;
        private float showIntensity;
        private int currentStreak;
        private bool isBuzzerBeater;
        private bool isMissDip;
        private string activeScrollText = ScrollSwish;
        private float elapsed;
        private float lastScrollRebuild = -999f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public bool IsBound => isBound;
        public bool IsShowActive => showTimer > 0.01f && !isMissDip;
        public bool IsVenueEligible => venueEligible;
        public int BeamCount => beams.Count;
        public int VipNeonCount => vipNeons.Count;
        public int LedBoardCount => ledBoards.Count;
        public int CurrentStreak => currentStreak;
        public string ActiveScrollText => activeScrollText;
        public float ShowTimer => showTimer;
        public bool HasFloorHotZone => floorHotZone != null && floorHotZone.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<ArenaBillboardAndBeamShowController>() != null) return;
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            driver.gameObject.AddComponent<ArenaBillboardAndBeamShowController>();
        }

        private void Awake()
        {
            ResolveRefs();
        }

        private void OnEnable()
        {
            ResolveRefs();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveRefs();
            TrySubscribe();
            TryAutoBindFromScene();
            SyncPause();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            TeardownRig();
        }

        private void LateUpdate()
        {
            if (liveDriver == null) ResolveRefs();
            TrySubscribe();
            SyncPause();
            RefreshVenueEligibility();
            if (!isBound && venueEligible)
                TryAutoBindFromScene();
        }

        private void Update()
        {
            if (!isBound || isPaused) return;
            if (!venueEligible)
            {
                // GRK-22: hide leftover beams/boards and clear any residual particles under showRoot
                if (showRoot != null && showRoot.activeSelf)
                    GrkVenueFxLifecycle.HideRoot(showRoot);
                return;
            }
            if (showRoot != null && !showRoot.activeSelf) showRoot.SetActive(true);
            StepTime(Time.deltaTime);
        }

        /// <summary>Editor / verifier pump (PIT-02 pause still respected via SetPaused).</summary>
        public void StepTime(float dt)
        {
            if (!isBound || isPaused || dt <= 0f) return;
            elapsed += dt;
            if (showTimer > 0f) showTimer = Mathf.Max(0f, showTimer - dt);

            float norm = showDuration > 0f ? Mathf.Clamp01(showTimer / showDuration) : 0f;
            float env = norm * norm * (3f - 2f * norm); // smoothstep envelope

            AnimateBeams(env, dt);
            AnimateVipNeon(env);
            AnimateLedScroll(env, dt);
            AnimateFloorHotZone(env);
        }

        /// <summary>
        /// Bind exclusive show geometry beside an indoor / theater90s venue root.
        /// Safe to call repeatedly (rebuilds rig).
        /// </summary>
        public void BindVenue(GameObject venueRoot, bool theater)
        {
            TeardownRig();
            isTheater = theater;
            venueEligible = true;
            isBound = false;
            if (venueRoot == null) return;

            showRoot = new GameObject(theater ? "GRK06_TheaterLightShow" : "GRK06_IndoorLightShow");
            showRoot.transform.SetParent(transform, false);

            BuildCeilingBeams(theater);
            BuildVipNeon(theater);
            BuildLedBoards(theater);
            BuildFloorHotZone(theater);

            isBound = true;
            ResetOnSwitch();
        }

        /// <summary>
        /// Public trigger API matching Web frenzy/arena make path.
        /// <paramref name="streak"/> is the post-make HotHand streak; buzzer-beater forces 3PT KING copy.
        /// </summary>
        public void TriggerThreePointMake(int streak, Vector3 shooterWorldPos, bool buzzerBeater = false)
        {
            if (!venueEligible) return;
            if (!isBound) TryAutoBindFromScene();
            if (!isBound || !venueEligible) return;

            currentStreak = Mathf.Max(1, streak);
            isBuzzerBeater = buzzerBeater;
            isMissDip = false;
            activeScrollText = ResolveScrollText(currentStreak, buzzerBeater);
            showDuration = buzzerBeater ? 3.6f : (currentStreak >= 5 ? 3.2f : (currentStreak >= 3 ? 2.8f : 1.9f));
            showTimer = showDuration;
            showIntensity = Mathf.Clamp(0.9f + (currentStreak - 1) * 0.22f + (buzzerBeater ? 0.35f : 0f), 0.9f, 2.1f);
            lastScrollRebuild = -999f;
            RebuildLedTextures(force: true);

            if (floorHotZone != null)
            {
                floorHotZone.SetActive(currentStreak >= 3 || buzzerBeater);
                floorHotZone.transform.position = new Vector3(shooterWorldPos.x, 0.024f, shooterWorldPos.z);
                float scale = 3.0f + Mathf.Min(currentStreak, 8) * 0.55f + (buzzerBeater ? 1.2f : 0f);
                floorHotZone.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        public void TriggerMiss()
        {
            if (!isBound) return;
            currentStreak = 0;
            isBuzzerBeater = false;
            isMissDip = true;
            activeScrollText = string.Empty;
            showDuration = 0.7f;
            showTimer = showDuration;
            showIntensity = 0.4f;
            if (floorHotZone != null) floorHotZone.SetActive(false);
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
        }

        public void ResetOnSwitch()
        {
            showTimer = 0f;
            showDuration = 0f;
            showIntensity = 0f;
            currentStreak = 0;
            isBuzzerBeater = false;
            isMissDip = false;
            activeScrollText = ScrollSwish;
            elapsed = 0f;
            isPaused = false;

            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                if (b.spot != null)
                {
                    b.spot.intensity = b.baseIntensity;
                    b.spot.enabled = true;
                    b.spot.transform.rotation = Quaternion.Euler(78f, b.baseYaw, 0f);
                }
                if (b.shaft != null) b.shaft.gameObject.SetActive(false);
            }

            for (int i = 0; i < vipNeons.Count; i++)
            {
                if (vipNeons[i].mat != null)
                    vipNeons[i].mat.SetColor(ColorId, vipNeons[i].baseColor);
            }
            if (floorHotZone != null) floorHotZone.SetActive(false);
        }

        /// <summary>GRK-22 verifier: force hide show root with particle clear.</summary>
        public void ForceDeactivateForVerify()
        {
            venueEligible = false;
            GrkVenueFxLifecycle.HideRoot(showRoot);
        }

        public GameObject FxRoot => showRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(showRoot);

        public void SetVenueEligible(bool eligible)
        {
            venueEligible = eligible;
            if (!eligible) ResetOnSwitch();
        }

        private static string ResolveScrollText(int streak, bool buzzer)
        {
            if (buzzer) return ScrollThreePtKing;
            if (streak >= 5) return ScrollOnFire;
            if (streak >= 3) return ScrollOnFire;
            return ScrollSwish;
        }

        private void ResolveRefs()
        {
            if (liveDriver == null)
                liveDriver = GetComponent<TrainingGymRackRushDriver>() ?? FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (venueManager == null)
                venueManager = FindFirstObjectByType<VenuePresetManager>();
        }

        private void RefreshVenueEligibility()
        {
            if (venueManager != null)
            {
                var v = venueManager.ActiveVenue;
                venueEligible = v == VenuePresetKind.Indoor || v == VenuePresetKind.Theater90s;
                return;
            }
            // Fallback: IndoorArenaAtmosphere present & visible implies flagship indoor bowl.
            var arena = FindFirstObjectByType<IndoorArenaAtmosphere>();
            if (arena != null && arena.gameObject.activeInHierarchy)
                venueEligible = true;
        }

        private void TryAutoBindFromScene()
        {
            RefreshVenueEligibility();
            if (!venueEligible) return;

            bool theater = venueManager != null && venueManager.ActiveVenue == VenuePresetKind.Theater90s;
            GameObject root = null;
            string[] names = theater
                ? new[] { "theater90s_APlus", "Theater90s", "theater90s" }
                : new[] { "indoor_APlus", "IndoorArena", "indoor" };
            for (int i = 0; i < names.Length && root == null; i++)
            {
                var go = GameObject.Find(names[i]);
                if (go != null) root = go;
            }
            if (root == null)
            {
                // Still build a self-contained show rig under this host (verifier / isolated scene).
                BindVenue(gameObject, theater);
                return;
            }
            BindVenue(root, theater);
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
            subscribedSession = liveDriver.Session;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null && noticeSubscribed)
                subscribedSession.NoticePublished -= HandleNotice;
            else if (liveDriver != null && liveDriver.Session != null && noticeSubscribed)
                liveDriver.Session.NoticePublished -= HandleNotice;
            noticeSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            RefreshVenueEligibility();
            if (!venueEligible) return;

            if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                if (made)
                {
                    int streak = liveDriver != null ? liveDriver.HotHand.CurrentStreak : Mathf.Max(1, currentStreak + 1);
                    if (streak <= 0) streak = 1;
                    Vector3 shooter = ResolveShooterPos();
                    bool buzzer = IsLikelyBuzzerBeater();
                    // Also treat HotHand last hero moment if already recorded this frame.
                    if (liveDriver != null && liveDriver.HotHand.LastHeroMoment == AiBA.Gameplay.HeroMomentKind.BuzzerBeater)
                        buzzer = true;
                    TriggerThreePointMake(streak, shooter, buzzer);
                }
                else
                {
                    TriggerMiss();
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded || notice.kind == RackRushEvent.LevelEnded)
            {
                // Keep last show briefly; reset on next bind/switch.
            }
        }

        private Vector3 ResolveShooterPos()
        {
            // PIT-03: never hardcode (0,0,-0.05)
            if (liveDriver != null && liveDriver.Session != null)
            {
                var o = liveDriver.Session.CurrentShooterOrigin;
                return new Vector3((float)o.x, 0f, (float)o.z);
            }
            return new Vector3(0f, 0f, -0.05f);
        }

        private bool IsLikelyBuzzerBeater()
        {
            if (liveDriver == null || liveDriver.Session == null) return false;
            // Rack-rush clock ticks ~60Hz; treat final second as buzzer window.
            return liveDriver.Session.Current.remainingTicks <= 60;
        }

        private void SyncPause()
        {
            if (liveDriver == null) return;
            // PIT-02: never Time.timeScale
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != isPaused)
                SetPaused(paused);
        }

        private void BuildCeilingBeams(bool theater)
        {
            // U-LIGHTSHOW-01 / R5 / R8: do NOT spawn Spot+Quad shafts.
            // Official volumetric columns are owned solely by IndoorArenaAtmosphere
            // (Web buildArenaVolumetricBeams: indoor 2 @ 0.068, theater 3 @ 0.105).
            // Previous GRK-06 path used 3 spots for both venues and fought the Fresnel cylinders.
            beams.Clear();
            _ = theater;
        }

        private void BuildVipNeon(bool theater)
        {
            vipNeons.Clear();
            // Courtside VIP suite neon strips (upper bowl ledge)
            var positions = new Vector3[]
            {
                new Vector3(9.6f, theater ? 8.8f : 9.4f, -2.0f),
                new Vector3(-9.6f, theater ? 8.8f : 9.4f, -2.0f),
                new Vector3(9.6f, theater ? 8.8f : 9.4f, -6.5f),
                new Vector3(-9.6f, theater ? 8.8f : 9.4f, -6.5f),
                new Vector3(0f, theater ? 11.2f : 12.0f, -12.5f),
                new Vector3(0f, theater ? 11.2f : 12.0f, 4.5f),
            };

            Shader glow = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                          ?? Shader.Find("AiBA/AdditiveGlow")
                          ?? Shader.Find("Legacy Shaders/Particles/Additive")
                          ?? Shader.Find("Sprites/Default");

            for (int i = 0; i < positions.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"GRK06_VipNeon_{i}";
                go.transform.SetParent(showRoot.transform, false);
                go.transform.position = positions[i];
                go.transform.localScale = new Vector3(3.6f, 0.12f, 0.22f);
                var col = go.GetComponent<Collider>();
                if (col != null) DestroyImmediateSafe(col);
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mat = new Material(glow);
                Color c = theater
                    ? new Color(1f, 0.45f, 0.18f, 0.55f)
                    : new Color(0.95f, 0.75f, 0.25f, 0.55f);
                if (i == 4 || i == 5)
                    c = theater ? new Color(1f, 0.25f, 0.35f, 0.65f) : new Color(0.55f, 0.85f, 1f, 0.65f);
                mat.SetColor(ColorId, c);
                mr.sharedMaterial = mat;
                vipNeons.Add(new NeonStrip { renderer = mr, mat = mat, baseColor = c, phase = i * 0.85f });
            }
        }

        private void BuildLedBoards(bool theater)
        {
            ledBoards.Clear();
            EnsureScrollAtlas();

            Shader sh = Shader.Find("Unlit/Transparent")
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Legacy Shaders/Transparent/Diffuse");

            var boardSpecs = new (Vector3 pos, Vector3 scale, float yaw)[]
            {
                (new Vector3(0f, theater ? 13.6f : 14.4f, -14.2f), new Vector3(14f, 1.1f, 1f), 0f),
                (new Vector3(12.8f, theater ? 10.5f : 11.2f, -4.0f), new Vector3(10f, 0.9f, 1f), 90f),
                (new Vector3(-12.8f, theater ? 10.5f : 11.2f, -4.0f), new Vector3(10f, 0.9f, 1f), -90f),
            };

            for (int i = 0; i < boardSpecs.Length; i++)
            {
                var sp = boardSpecs[i];
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"GRK06_LedBoard_{i}";
                go.transform.SetParent(showRoot.transform, false);
                go.transform.position = sp.pos;
                go.transform.rotation = Quaternion.Euler(0f, sp.yaw, 0f);
                go.transform.localScale = sp.scale;
                var col = go.GetComponent<Collider>();
                if (col != null) DestroyImmediateSafe(col);
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var tex = new Texture2D(512, 64, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                PaintScrollTexture(tex, ScrollSwish, theater);

                var mat = new Material(sh);
                mat.mainTexture = tex;
                mat.SetColor(ColorId, Color.white);
                mr.sharedMaterial = mat;

                ledBoards.Add(new LedBoard
                {
                    root = go.transform,
                    renderer = mr,
                    mat = mat,
                    tex = tex,
                    scrollPhase = i * 0.33f
                });
            }
        }

        private void BuildFloorHotZone(bool theater)
        {
            floorHotZone = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorHotZone.name = "GRK06_FloorHotZone";
            floorHotZone.transform.SetParent(showRoot.transform, false);
            floorHotZone.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floorHotZone.transform.position = new Vector3(0f, 0.024f, -0.05f);
            var col = floorHotZone.GetComponent<Collider>();
            if (col != null) DestroyImmediateSafe(col);

            floorHotTex = BuildHotZoneTexture(128);
            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("AiBA/AdditiveGlow")
                        ?? Shader.Find("Legacy Shaders/Particles/Additive")
                        ?? Shader.Find("Sprites/Default");
            floorHotMat = new Material(sh);
            floorHotMat.mainTexture = floorHotTex;
            Color c = theater ? new Color(1f, 0.55f, 0.18f, 0f) : new Color(1f, 0.82f, 0.22f, 0f);
            floorHotMat.SetColor(ColorId, c);
            floorHotZone.GetComponent<MeshRenderer>().sharedMaterial = floorHotMat;
            floorHotZone.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            floorHotZone.SetActive(false);
        }

        private void AnimateBeams(float env, float dt)
        {
            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                if (b.spot == null) continue;
                if (isMissDip)
                {
                    b.spot.intensity = b.baseIntensity * (1f - env * 0.35f);
                    if (b.shaft != null) b.shaft.gameObject.SetActive(false);
                    continue;
                }

                float sweep = Mathf.Sin(elapsed * (1.6f + i * 0.35f) + b.phase) * (22f + showIntensity * 8f);
                float pitch = 72f + Mathf.Sin(elapsed * 2.1f + b.phase) * 6f * env;
                b.spot.transform.rotation = Quaternion.Euler(pitch, b.baseYaw + sweep * Mathf.Max(env, 0.15f), 0f);

                float pulse = 0.55f + 0.45f * Mathf.Sin(elapsed * 9f + b.phase);
                b.spot.intensity = b.baseIntensity * (1f + env * pulse * 1.4f * showIntensity);
                b.spot.enabled = true;

                if (b.shaft != null)
                {
                    bool on = env > 0.05f || currentStreak >= 3;
                    b.shaft.gameObject.SetActive(on);
                    if (on)
                    {
                        var mr = b.shaft.GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty(ColorId))
                        {
                            Color c = b.spot.color;
                            c.a = Mathf.Clamp01(0.08f + env * 0.35f * showIntensity);
                            mr.sharedMaterial.SetColor(ColorId, c);
                        }
                    }
                }
            }
        }

        private void AnimateVipNeon(float env)
        {
            for (int i = 0; i < vipNeons.Count; i++)
            {
                var n = vipNeons[i];
                if (n.mat == null) continue;
                if (isMissDip)
                {
                    Color dim = n.baseColor;
                    dim.a *= 1f - env * 0.5f;
                    n.mat.SetColor(ColorId, dim);
                    continue;
                }

                // Neon flicker: irregular strobe + wave across VIP ledge
                float flicker = 0.55f + 0.45f * Mathf.PerlinNoise(elapsed * 7.5f + n.phase, n.phase * 3.1f);
                float wave = 0.5f + 0.5f * Mathf.Sin(elapsed * 11f + n.phase * 2f);
                float boost = Mathf.Lerp(0.35f, 1f, env) * showIntensity;
                Color c = n.baseColor;
                float mul = Mathf.Lerp(0.55f, 1.85f, flicker * wave) * (0.4f + boost);
                c.r = Mathf.Clamp01(n.baseColor.r * mul);
                c.g = Mathf.Clamp01(n.baseColor.g * mul);
                c.b = Mathf.Clamp01(n.baseColor.b * mul);
                c.a = Mathf.Clamp01(n.baseColor.a * (0.5f + env * 0.9f));
                n.mat.SetColor(ColorId, c);

                // Optional Standard emission if material supports it
                if (n.mat.HasProperty(EmissionColorId))
                {
                    Color em = c * (1.2f + env * 2.5f);
                    em.a = 1f;
                    n.mat.SetColor(EmissionColorId, em);
                }
            }
        }

        private void AnimateLedScroll(float env, float dt)
        {
            if (ledBoards.Count == 0) return;
            if (env > 0.02f && !isMissDip && (elapsed - lastScrollRebuild) > 0.12f)
            {
                RebuildLedTextures(force: false);
                lastScrollRebuild = elapsed;
            }

            for (int i = 0; i < ledBoards.Count; i++)
            {
                var board = ledBoards[i];
                if (board.mat == null) continue;
                float speed = (currentStreak >= 3 || isBuzzerBeater) ? 1.8f : 0.9f;
                board.scrollPhase += dt * speed * (0.35f + env);
                // UV scroll via material offset
                board.mat.mainTextureOffset = new Vector2(-board.scrollPhase * 0.35f, 0f);
                Color tint = isMissDip
                    ? new Color(0.4f, 0.4f, 0.45f, 0.5f)
                    : Color.Lerp(new Color(0.55f, 0.55f, 0.6f, 0.55f),
                        isTheater ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(1f, 0.95f, 0.55f, 1f),
                        Mathf.Clamp01(env * showIntensity));
                board.mat.SetColor(ColorId, tint);
                ledBoards[i] = board;
            }
        }

        private void AnimateFloorHotZone(float env)
        {
            if (floorHotZone == null || floorHotMat == null) return;
            bool active = !isMissDip && (currentStreak >= 3 || isBuzzerBeater) && env > 0.02f;
            floorHotZone.SetActive(active);
            if (!active) return;

            float pulse = 0.55f + 0.45f * Mathf.Sin(elapsed * 8.5f);
            float alpha = Mathf.Clamp01(env * (0.35f + currentStreak * 0.08f) * pulse * showIntensity);
            Color c = isTheater ? new Color(1f, 0.55f, 0.16f, alpha) : new Color(1f, 0.82f, 0.22f, alpha);
            floorHotMat.SetColor(ColorId, c);
            float spin = elapsed * 35f;
            floorHotZone.transform.rotation = Quaternion.Euler(90f, spin, 0f);
        }

        private void RebuildLedTextures(bool force)
        {
            string text = string.IsNullOrEmpty(activeScrollText) ? ScrollSwish : activeScrollText;
            for (int i = 0; i < ledBoards.Count; i++)
            {
                var board = ledBoards[i];
                if (board.tex == null) continue;
                PaintScrollTexture(board.tex, text, isTheater);
                board.mat.mainTexture = board.tex;
            }
        }

        private void EnsureScrollAtlas()
        {
            if (scrollAtlas != null) return;
            scrollAtlas = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        }

        private static void PaintScrollTexture(Texture2D tex, string message, bool theater)
        {
            int w = tex.width;
            int h = tex.height;
            // Dark LED panel background
            Color bg = theater ? new Color(0.08f, 0.03f, 0.02f, 0.92f) : new Color(0.02f, 0.04f, 0.10f, 0.92f);
            Color fg = theater ? new Color(1f, 0.78f, 0.22f, 1f) : new Color(1f, 0.92f, 0.35f, 1f);
            Color accent = theater ? new Color(1f, 0.35f, 0.18f, 1f) : new Color(0.45f, 0.85f, 1f, 1f);

            var px = new Color32[w * h];
            byte br = (byte)Mathf.RoundToInt(Mathf.Clamp01(bg.r) * 255f);
            byte bgb = (byte)Mathf.RoundToInt(Mathf.Clamp01(bg.g) * 255f);
            byte bb = (byte)Mathf.RoundToInt(Mathf.Clamp01(bg.b) * 255f);
            byte ba = (byte)Mathf.RoundToInt(Mathf.Clamp01(bg.a) * 255f);
            var bg32 = new Color32(br, bgb, bb, ba);
            for (int i = 0; i < px.Length; i++) px[i] = bg32;

            // Simple 5x7 bitmap font blit (uppercase + ! + space + digits)
            string wave = (message + "   ★   ").ToUpperInvariant();
            // Repeat to fill width
            string full = wave + wave + wave;
            int cursor = 6;
            for (int ci = 0; ci < full.Length && cursor < w - 8; ci++)
            {
                char ch = full[ci];
                Color use = (ci % 17 < 9) ? fg : accent;
                cursor += BlitGlyph(px, w, h, cursor, h / 2 - 3, ch, use) + 2;
            }

            // Scanline LED feel
            for (int y = 0; y < h; y++)
            {
                if ((y % 3) == 0)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        var c = px[i];
                        c.r = (byte)(c.r * 0.72f);
                        c.g = (byte)(c.g * 0.72f);
                        c.b = (byte)(c.b * 0.72f);
                        px[i] = c;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
        }

        private static int BlitGlyph(Color32[] px, int w, int h, int x0, int y0, char ch, Color color)
        {
            byte[] rows = GlyphRows(ch);
            byte cr = (byte)Mathf.RoundToInt(Mathf.Clamp01(color.r) * 255f);
            byte cg = (byte)Mathf.RoundToInt(Mathf.Clamp01(color.g) * 255f);
            byte cb = (byte)Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f);
            byte ca = (byte)Mathf.RoundToInt(Mathf.Clamp01(color.a) * 255f);
            var c32 = new Color32(cr, cg, cb, ca);
            for (int row = 0; row < 7; row++)
            {
                byte bits = rows[row];
                for (int col = 0; col < 5; col++)
                {
                    if ((bits & (1 << (4 - col))) == 0) continue;
                    int x = x0 + col;
                    // Wave2: Texture2D y=0 is bottom; glyph row 0 is top of letter → flip V.
                    int y = y0 + (6 - row);
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    px[y * w + x] = c32;
                    // fatten LED pixels
                    if (x + 1 < w) px[y * w + x + 1] = c32;
                    if (y + 1 < h) px[(y + 1) * w + x] = c32;
                }
            }
            return 6;
        }

        private static byte[] GlyphRows(char ch)
        {
            // 5x7 bit rows, MSB = left
            switch (ch)
            {
                case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
                case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
                case 'D': return new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E };
                case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
                case 'F': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
                case 'G': return new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0E };
                case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
                case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
                case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
                case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
                case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
                case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
                case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
                case '3': return new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E };
                case '!': return new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 };
                case '★':
                case '*': return new byte[] { 0x04, 0x15, 0x0E, 0x1F, 0x0E, 0x15, 0x04 };
                case ' ': return new byte[] { 0, 0, 0, 0, 0, 0, 0 };
                default: return new byte[] { 0x1F, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1F };
            }
        }

        private static Texture2D BuildHotZoneTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.70f) / 0.12f, 2f));
                    float core = Mathf.Clamp01(1f - r * 1.2f) * 0.4f;
                    float a = Mathf.Clamp01(ring * 0.95f + core) * Mathf.Clamp01((1f - r) * 3.5f);
                    // PIT-01 Color32 bytes
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    byte wb = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.55f + ring) * 255f);
                    px[y * size + x] = new Color32(wb, wb, (byte)(wb * 0.55f), ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        private void TeardownRig()
        {
            beams.Clear();
            vipNeons.Clear();
            for (int i = 0; i < ledBoards.Count; i++)
            {
                if (ledBoards[i].tex != null) DestroyImmediateSafe(ledBoards[i].tex);
            }
            ledBoards.Clear();
            if (floorHotTex != null) { DestroyImmediateSafe(floorHotTex); floorHotTex = null; }
            if (floorHotMat != null) { DestroyImmediateSafe(floorHotMat); floorHotMat = null; }
            floorHotZone = null;
            if (showRoot != null) { DestroyImmediateSafe(showRoot); showRoot = null; }
            isBound = false;
        }

        private static void DestroyImmediateSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
