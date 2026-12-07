using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-23 · Exclusive indoor / theater90s near-crowd + courtside bench overlay.
    /// Composes with AGY <see cref="VenueCrowdReactionController"/> / <see cref="IndoorArenaAtmosphere"/>
    /// and AVA-P14 <see cref="SpectatorCrowdInstanced"/> (PIT-04): does NOT rewrite their meshes or
    /// become a second crowd director — spawns clearly marked GRK-23 articulated front-row fans and
    /// bench players that stand, wave towels, and clap on made shots with bigger non-puppet motion.
    /// GRK-30: capsule torso/limbs for less Minecraft silhouette in wide shots (still procedural proxies)
    /// and improved lit materials.
    /// Lifecycle: HideRoot on leave + pause via GrkVenueFxLifecycle / IsGameplayPaused||IsInMenu (PIT-02).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CourtsideCrowdBenchEnhancer : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16";
        public const string RootName = "GRK23_CourtsideCrowdBench";

        private enum ActorKind : byte
        {
            FrontRowFan = 0,
            BenchPlayer = 1
        }

        public enum ReactionPhase : byte
        {
            Idle = 0,
            Rise = 1,
            Cheer = 2,
            Settle = 3
        }

        private struct Actor
        {
            public ActorKind kind;
            public Transform root;
            public Transform hips;
            public Transform torso;
            public Transform head;
            public Transform armL;
            public Transform armR;
            public Transform towel;
            public Transform handL;
            public Transform handR;
            public Vector3 restRootPos;
            public Quaternion restRootRot;
            public float phase;
            public float waveDelay;
            public float standBoost;
            public float clapBias;
            public bool holdsTowel;
        }

        private readonly List<Actor> actors = new List<Actor>(48);
        private readonly List<Material> ownedMaterials = new List<Material>(32);

        private GameObject fxRoot;
        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool built;
        private bool hasGrk30CrowdSilhouette;
        private bool venueEligible;
        private bool verifyForced;
        private bool lastPaused;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);

        private float simTime;
        private float reactionAge;
        private float reactionDuration;
        private float reactionIntensity;
        private ReactionPhase phase = ReactionPhase.Idle;
        private int lastStreak;
        private float peakStandMeters;

        private Material jerseyPurple;
        private Material jerseyGold;
        private Material jerseyWarm;
        private Material jerseyCream;
        private Material pantsMat;
        private Material skinLight;
        private Material skinMid;
        private Material skinDark;
        private Material towelWhite;
        private Material towelAccent;
        private Material shoeMat;
        private Material benchMat;

        public bool IsBuilt => built;
        public bool IsVenueEligible => venueEligible;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsNoticeSubscribed => noticeSubscribed;
        public int ActorCount => actors.Count;
        public bool HasGrk30CrowdSilhouette => hasGrk30CrowdSilhouette && ActorCount > 0;
        public int FrontRowCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < actors.Count; i++)
                    if (actors[i].kind == ActorKind.FrontRowFan) n++;
                return n;
            }
        }
        public int BenchCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < actors.Count; i++)
                    if (actors[i].kind == ActorKind.BenchPlayer) n++;
                return n;
            }
        }
        public bool IsReacting => phase != ReactionPhase.Idle;
        public ReactionPhase CurrentPhase => phase;
        public float ReactionEnergy =>
            phase == ReactionPhase.Idle || reactionDuration <= 1e-4f
                ? 0f
                : Mathf.Clamp01(1f - reactionAge / reactionDuration) * reactionIntensity;
        public float PeakStandMeters => peakStandMeters;
        public GameObject FxRoot => fxRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(fxRoot);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            try
            {
                if (FindFirstObjectByType<CourtsideCrowdBenchEnhancer>() != null) return;
                var host = new GameObject("CourtsideCrowdBenchEnhancer");
                DontDestroyOnLoad(host);
                host.AddComponent<CourtsideCrowdBenchEnhancer>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK-23] AutoMount skipped: " + ex.Message);
            }
        }

        private void Awake()
        {
            ResolveRefs();
            TrySubscribe();
            RefreshVenueBinding(forceRebuild: false);
        }

        private void OnEnable()
        {
            ResolveRefs();
            TrySubscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            TearDownOwned();
        }

        private void LateUpdate()
        {
            if (verifyForced) return;
            ResolveRefs();
            TrySubscribe();
            RefreshVenueBinding(forceRebuild: false);
            SyncPause();
            if (!venueEligible || !built) return;
            if (lastPaused) return;
            StepMotion(Time.deltaTime);
        }

        public void ForceActivateForVerify(VenuePresetKind kind)
        {
            verifyForced = true;
            venueEligible = IsTargetVenue(kind);
            lastVenue = kind;
            SetPaused(false);
            if (venueEligible)
            {
                EnsureBuilt(kind);
                if (fxRoot != null) fxRoot.SetActive(true);
                ResetReactionPose();
            }
            else
            {
                GrkVenueFxLifecycle.HideRoot(fxRoot);
            }
        }

        public void ForceDeactivateForVerify()
        {
            venueEligible = false;
            verifyForced = true;
            ResetReactionPose();
            GrkVenueFxLifecycle.HideRoot(fxRoot);
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
        }

        public void TriggerMakeForVerify(int streak = 2, bool clutch = false)
        {
            TriggerMake(streak, clutch);
        }

        public void StepForVerify(float dt)
        {
            if (!built || lastPaused) return;
            StepMotion(Mathf.Max(0f, dt));
        }

        public void ResetOnSwitch()
        {
            ResetReactionPose();
        }

        public Bounds ComputeActorsBounds()
        {
            var b = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            for (int i = 0; i < actors.Count; i++)
            {
                if (actors[i].root == null) continue;
                var renderers = actors[i].root.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r] == null) continue;
                    if (!any) { b = renderers[r].bounds; any = true; }
                    else b.Encapsulate(renderers[r].bounds);
                }
            }
            return any ? b : new Bounds(new Vector3(-8.2f, 1.0f, -2f), new Vector3(2f, 2f, 6f));
        }

        private void RefreshVenueBinding(bool forceRebuild)
        {
            VenuePresetKind active = venueManager != null ? venueManager.ActiveVenue : VenuePresetKind.Indoor;
            bool eligible = IsTargetVenue(active);
            if (!forceRebuild && eligible == venueEligible && active == lastVenue && built)
                return;

            venueEligible = eligible;
            lastVenue = active;
            if (!eligible)
            {
                ResetReactionPose();
                GrkVenueFxLifecycle.HideRoot(fxRoot);
                return;
            }

            EnsureBuilt(active);
            if (fxRoot != null) fxRoot.SetActive(true);
        }

        private static bool IsTargetVenue(VenuePresetKind kind) =>
            kind == VenuePresetKind.Indoor || kind == VenuePresetKind.Theater90s;

        private void EnsureBuilt(VenuePresetKind kind)
        {
            if (built && fxRoot != null) return;

            TearDownOwned();
            bool theater = kind == VenuePresetKind.Theater90s;

            fxRoot = new GameObject(RootName);
            fxRoot.transform.SetParent(transform, false);

            BuildMaterials(theater);
            BuildFrontRowFans(theater);
            BuildBenchPlayers(theater);
            BuildSidelineAccentLights(theater);

            built = true;
            ResetReactionPose();
            hasGrk30CrowdSilhouette = actors.Count > 0;
            Debug.Log($"[GRK-23] built {actors.Count} exclusive courtside actors for {kind} (front={FrontRowCount} bench={BenchCount}); composes with AGY VenueCrowdReactionController / IndoorArenaAtmosphere");
        }

        private void BuildMaterials(bool theater)
        {
            jerseyPurple = MakeLit(new Color(0.34f, 0.14f, 0.55f), 0.12f, 0.48f, new Color(0.55f, 0.28f, 0.95f) * 0.18f);
            jerseyGold = MakeLit(new Color(0.86f, 0.68f, 0.18f), 0.22f, 0.55f, new Color(1.0f, 0.78f, 0.25f) * 0.22f);
            jerseyWarm = MakeLit(theater ? new Color(0.62f, 0.14f, 0.16f) : new Color(0.78f, 0.22f, 0.24f), 0.10f, 0.42f,
                (theater ? new Color(1f, 0.35f, 0.22f) : new Color(1f, 0.45f, 0.35f)) * 0.14f);
            jerseyCream = MakeLit(new Color(0.86f, 0.84f, 0.78f), 0.05f, 0.38f, Color.black);
            pantsMat = MakeLit(new Color(0.10f, 0.11f, 0.14f), 0.08f, 0.32f, Color.black);
            skinLight = MakeLit(new Color(0.88f, 0.72f, 0.58f), 0.02f, 0.36f, Color.black);
            skinMid = MakeLit(new Color(0.66f, 0.46f, 0.32f), 0.02f, 0.34f, Color.black);
            skinDark = MakeLit(new Color(0.42f, 0.28f, 0.20f), 0.02f, 0.32f, Color.black);
            towelWhite = MakeLit(new Color(0.96f, 0.96f, 0.94f), 0.02f, 0.30f, new Color(0.85f, 0.85f, 0.9f) * 0.12f);
            towelAccent = MakeLit(
                theater ? new Color(0.78f, 0.18f, 0.16f) : new Color(0.42f, 0.18f, 0.62f),
                0.06f, 0.40f,
                (theater ? new Color(1f, 0.35f, 0.2f) : new Color(0.7f, 0.35f, 1f)) * 0.25f);
            shoeMat = MakeLit(new Color(0.12f, 0.12f, 0.14f), 0.18f, 0.45f, Color.black);
            benchMat = MakeLit(theater ? new Color(0.28f, 0.16f, 0.10f) : new Color(0.14f, 0.15f, 0.18f), 0.15f, 0.35f, Color.black);
        }

        private void BuildFrontRowFans(bool theater)
        {
            var group = new GameObject("GRK23_FrontRowFans");
            group.transform.SetParent(fxRoot.transform, false);

            // Left sideline first row — exclusive GRK-23 actors, slightly court-forward of AGY VIP chairs.
            int seed = theater ? 2317 : 2301;
            for (int i = 0; i < 10; i++)
            {
                seed = NextSeed(seed);
                float z = -6.4f + i * 0.95f + ((seed % 9) - 4) * 0.015f;
                float x = -8.05f - (seed % 5) * 0.02f;
                float yaw = 88f + ((seed % 11) - 5) * 1.2f;
                SpawnFan(group.transform, $"FrontFan_L_{i}", new Vector3(x, 0f, z), yaw, seed, theater, ActorKind.FrontRowFan);
            }

            // Right sideline sparse front-row for opposite close-ups
            for (int i = 0; i < 6; i++)
            {
                seed = NextSeed(seed);
                float z = -5.2f + i * 1.15f;
                float x = 8.08f + (seed % 4) * 0.02f;
                float yaw = -90f + ((seed % 9) - 4) * 1.1f;
                SpawnFan(group.transform, $"FrontFan_R_{i}", new Vector3(x, 0f, z), yaw, seed, theater, ActorKind.FrontRowFan);
            }
        }

        private void BuildBenchPlayers(bool theater)
        {
            var group = new GameObject("GRK23_BenchPlayers");
            group.transform.SetParent(fxRoot.transform, false);

            // Wooden/metal bench along right sideline near scorers (coexists with GRK-19 tech table at +8.35).
            var bench = CreateBox(group.transform, "BenchSeat",
                new Vector3(8.55f, 0.28f, -0.2f), new Vector3(0.55f, 0.12f, 4.6f), Quaternion.identity, benchMat);
            CreateBox(group.transform, "BenchBack",
                new Vector3(8.78f, 0.62f, -0.2f), new Vector3(0.08f, 0.55f, 4.6f), Quaternion.identity, benchMat);
            CreateBox(group.transform, "BenchLegA",
                new Vector3(8.55f, 0.12f, 1.8f), new Vector3(0.42f, 0.24f, 0.12f), Quaternion.identity, benchMat);
            CreateBox(group.transform, "BenchLegB",
                new Vector3(8.55f, 0.12f, -2.2f), new Vector3(0.42f, 0.24f, 0.12f), Quaternion.identity, benchMat);

            int seed = theater ? 7721 : 7703;
            for (int i = 0; i < 5; i++)
            {
                seed = NextSeed(seed);
                float z = -2.0f + i * 0.95f;
                float x = 8.42f;
                float yaw = -92f + ((seed % 7) - 3) * 1.5f;
                SpawnFan(group.transform, $"BenchPlayer_{i}", new Vector3(x, 0.28f, z), yaw, seed, theater, ActorKind.BenchPlayer);
            }

            // Keep reference so bench geometry isn't optimized away by unused local.
            if (bench == null) { /* no-op */ }
        }

        private void BuildSidelineAccentLights(bool theater)
        {
            var lightGo = new GameObject("GRK23_CourtsideRimLight");
            lightGo.transform.SetParent(fxRoot.transform, false);
            lightGo.transform.position = new Vector3(-6.8f, 3.4f, -2.5f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 14f;
            l.spotAngle = 55f;
            l.intensity = theater ? 1.15f : 1.35f;
            l.color = theater ? new Color(1f, 0.82f, 0.62f) : new Color(0.92f, 0.88f, 1f);
            l.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(-8.1f, 0.9f, -2f) - lightGo.transform.position, Vector3.up);

            var fillGo = new GameObject("GRK23_BenchFill");
            fillGo.transform.SetParent(fxRoot.transform, false);
            fillGo.transform.position = new Vector3(7.2f, 2.8f, -0.4f);
            var f = fillGo.AddComponent<Light>();
            f.type = LightType.Point;
            f.range = 8f;
            f.intensity = theater ? 0.55f : 0.65f;
            f.color = theater ? new Color(1f, 0.70f, 0.45f) : new Color(0.75f, 0.85f, 1f);
            f.shadows = LightShadows.None;
        }

        private void SpawnFan(Transform parent, string name, Vector3 worldPos, float yawDeg, int seed, bool theater, ActorKind kind)
        {
            bool bench = kind == ActorKind.BenchPlayer;
            Material[] tops = { jerseyPurple, jerseyGold, jerseyWarm, jerseyCream, jerseyPurple, jerseyGold };
            Material[] skins = { skinLight, skinMid, skinDark };
            Material top = tops[Math.Abs(seed) % tops.Length];
            if (bench) top = (seed & 1) == 0 ? jerseyPurple : jerseyGold;
            if (theater && !bench && (seed % 5 == 0)) top = jerseyWarm;
            Material skin = skins[Math.Abs(seed >> 3) % skins.Length];

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));

            // Articulated hierarchy — not a single bobbing cube (reduces puppet feel).
            var hips = new GameObject("Hips").transform;
            hips.SetParent(root.transform, false);
            hips.localPosition = new Vector3(0f, bench ? 0.18f : 0.36f, 0f);

            // GRK-30: capsule limbs/torso for organic silhouette (was pure Minecraft cubes).
            var legs = CreateCapsule(hips, "Legs_GRK30", new Vector3(0f, 0.02f, 0.02f),
                new Vector3(0.28f, 0.20f, 0.28f), Quaternion.identity, pantsMat);
            CreateBox(hips, "ShoeL", new Vector3(-0.10f, -0.18f, 0.10f), new Vector3(0.12f, 0.08f, 0.22f), Quaternion.identity, shoeMat);
            CreateBox(hips, "ShoeR", new Vector3(0.10f, -0.18f, 0.10f), new Vector3(0.12f, 0.08f, 0.22f), Quaternion.identity, shoeMat);

            var torso = new GameObject("Torso").transform;
            torso.SetParent(hips, false);
            torso.localPosition = new Vector3(0f, 0.38f, 0f);
            CreateCapsule(torso, "Body_GRK30", Vector3.zero, new Vector3(0.34f, 0.28f, 0.24f), Quaternion.identity, top);
            // Jersey stripe accent (emissive rim read)
            CreateBox(torso, "Stripe", new Vector3(0f, 0.08f, 0.14f), new Vector3(0.28f, 0.06f, 0.02f), Quaternion.identity,
                bench ? jerseyGold : towelAccent);

            var head = new GameObject("Head").transform;
            head.SetParent(torso, false);
            head.localPosition = new Vector3(0f, 0.42f, 0.02f);
            var headGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            headGo.name = "Skull";
            headGo.transform.SetParent(head, false);
            headGo.transform.localScale = new Vector3(0.24f, 0.26f, 0.24f);
            DestroyCollider(headGo);
            var hmr = headGo.GetComponent<MeshRenderer>();
            hmr.sharedMaterial = skin;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;

            var armL = new GameObject("ArmL").transform;
            armL.SetParent(torso, false);
            armL.localPosition = new Vector3(-0.28f, 0.14f, 0f);
            CreateCapsule(armL, "Upper_GRK30", new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.16f, 0.09f), Quaternion.identity, top);
            var handL = CreateCapsule(armL, "HandL_GRK30", new Vector3(0f, -0.30f, 0.02f), new Vector3(0.08f, 0.06f, 0.08f), Quaternion.identity, skin).transform;

            var armR = new GameObject("ArmR").transform;
            armR.SetParent(torso, false);
            armR.localPosition = new Vector3(0.28f, 0.14f, 0f);
            CreateCapsule(armR, "Upper_GRK30", new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.16f, 0.09f), Quaternion.identity, top);
            var handR = CreateCapsule(armR, "HandR_GRK30", new Vector3(0f, -0.30f, 0.02f), new Vector3(0.08f, 0.06f, 0.08f), Quaternion.identity, skin).transform;

            Transform towel = null;
            bool holdsTowel = true; // GRK-23: always show towel for readable courtside close-ups
            if (holdsTowel)
            {
                var towelRoot = new GameObject("Towel").transform;
                towelRoot.SetParent(handR, false);
                towelRoot.localPosition = new Vector3(0f, -0.02f, 0.02f);
                CreateBox(towelRoot, "TowelCloth", new Vector3(0f, -0.32f, 0.04f), new Vector3(0.34f, 0.62f, 0.05f), Quaternion.identity, towelWhite);
                CreateBox(towelRoot, "TowelStripe", new Vector3(0f, -0.32f, 0.07f), new Vector3(0.34f, 0.12f, 0.02f), Quaternion.identity, towelAccent);
                towel = towelRoot;
            }

            // Silence unused warning for legs local
            if (legs == null) { }

            actors.Add(new Actor
            {
                kind = kind,
                root = root.transform,
                hips = hips,
                torso = torso,
                head = head,
                armL = armL,
                armR = armR,
                towel = towel,
                handL = handL,
                handR = handR,
                restRootPos = root.transform.position,
                restRootRot = root.transform.rotation,
                phase = (seed % 1000) * 0.017f,
                waveDelay = (seed % 7) * 0.045f + (bench ? 0.05f : 0f),
                standBoost = bench ? 1.35f : 1.0f,
                clapBias = 0.55f + (seed % 9) * 0.05f,
                holdsTowel = holdsTowel
            });
        }

        private void TriggerMake(int streak, bool clutch)
        {
            if (!built || !venueEligible) return;
            lastStreak = Mathf.Max(1, streak);
            reactionIntensity = Mathf.Clamp(0.95f + (lastStreak - 1) * 0.12f + (clutch ? 0.25f : 0f), 0.95f, 1.55f);
            reactionDuration = clutch ? 2.85f : 2.45f;
            reactionAge = 0f;
            phase = ReactionPhase.Rise;
            peakStandMeters = 0f;
        }

        private void StepMotion(float dt)
        {
            if (dt <= 0f || !built) return;
            simTime += dt;

            if (phase != ReactionPhase.Idle)
            {
                reactionAge += dt;
                float riseEnd = 0.32f;
                float cheerEnd = reactionDuration * 0.72f;
                if (reactionAge < riseEnd) phase = ReactionPhase.Rise;
                else if (reactionAge < cheerEnd) phase = ReactionPhase.Cheer;
                else if (reactionAge < reactionDuration) phase = ReactionPhase.Settle;
                else
                {
                    phase = ReactionPhase.Idle;
                    reactionAge = 0f;
                    reactionDuration = 0f;
                }
            }

            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                if (a.root == null) continue;
                ApplyActorPose(ref a, i);
                actors[i] = a;
            }
        }

        private void ApplyActorPose(ref Actor a, int index)
        {
            float idleBob = Mathf.Sin(simTime * 1.55f + a.phase) * 0.012f;
            float idleLean = Mathf.Sin(simTime * 0.85f + a.phase * 1.3f) * 2.2f;
            float headYaw = Mathf.Sin(simTime * 1.1f + a.phase * 0.7f) * 6f;

            float stand = 0f;
            float armWave = 0f;
            float clap = 0f;
            float towelFlap = 0f;
            float cheerLean = 0f;

            if (phase != ReactionPhase.Idle && reactionDuration > 0f)
            {
                float localAge = Mathf.Max(0f, reactionAge - a.waveDelay);
                float localNorm = Mathf.Clamp01(localAge / Mathf.Max(0.2f, reactionDuration - a.waveDelay));
                // Smooth envelope — cubic ease, not a hard sine puppet jump.
                float env = SmoothEnvelope(localNorm);
                float rise = EaseOutCubic(Mathf.Clamp01(localAge / 0.35f));
                stand = env * rise * (a.kind == ActorKind.BenchPlayer ? 0.22f : 0.14f) * a.standBoost * reactionIntensity;

                // Desynced arm arcs (opposite phase L/R + per-actor offset) → wave / clap, not mirrored puppet.
                float waveFast = Mathf.Sin(localAge * (7.2f + a.clapBias) + a.phase);
                float waveSlow = Mathf.Sin(localAge * 3.4f + a.phase * 1.7f);
                armWave = env * (0.55f * waveFast + 0.35f * waveSlow) * reactionIntensity;
                clap = env * Mathf.Abs(Mathf.Sin(localAge * 10.5f + a.phase)) * a.clapBias * reactionIntensity;
                towelFlap = env * (0.7f * Mathf.Sin(localAge * 11.0f + a.phase * 2.1f) + 0.3f * waveSlow) * reactionIntensity;
                cheerLean = env * 8f * reactionIntensity;

                if (stand > peakStandMeters) peakStandMeters = stand;
            }

            // Root lift (stand from seat)
            a.root.position = a.restRootPos + Vector3.up * (idleBob * 0.35f + stand);
            a.root.rotation = a.restRootRot;

            // Hips / torso / head — layered organic offsets
            if (a.hips != null)
            {
                a.hips.localRotation = Quaternion.Euler(-3f - cheerLean * 0.35f + idleLean * 0.25f, 0f, 0f);
                a.hips.localPosition = new Vector3(0f, a.kind == ActorKind.BenchPlayer ? 0.18f : 0.36f, 0f)
                    + Vector3.up * (stand * 0.08f);
            }
            if (a.torso != null)
            {
                a.torso.localRotation = Quaternion.Euler(-4f - cheerLean * 0.55f, idleLean * 0.4f, armWave * 2.5f);
            }
            if (a.head != null)
            {
                a.head.localRotation = Quaternion.Euler(-6f - cheerLean * 0.25f, headYaw + armWave * 4f, 0f);
            }

            // Arms: towel side swings big; clap side mirrors with offset
            float lSwing = -35f - armWave * 55f - clap * 35f;
            float rSwing = -25f + armWave * 60f + clap * 28f;
            if (a.holdsTowel)
            {
                rSwing = -75f + towelFlap * 95f;
                lSwing = -25f - clap * 48f + armWave * 18f;
            }
            else
            {
                // Two-handed clap: arms converge in front
                lSwing = -50f - clap * 55f + armWave * 12f;
                rSwing = -50f - clap * 55f - armWave * 12f;
            }

            if (a.armL != null)
                a.armL.localRotation = Quaternion.Euler(lSwing, 8f + idleLean, 12f + armWave * 6f);
            if (a.armR != null)
                a.armR.localRotation = Quaternion.Euler(rSwing, -10f - idleLean, -14f - armWave * 6f);

            if (a.towel != null)
            {
                // Secondary towel motion (lag behind arm) — soft cloth feel via delayed sine.
                float lag = Mathf.Sin(simTime * 9.5f + a.phase * 2.4f + reactionAge * 2f) * 22f * Mathf.Max(0.15f, ReactionEnergy);
                // Keep cloth facing roughly outward so thin slabs still read in courtside close-ups.
                a.towel.localRotation = Quaternion.Euler(25f + towelFlap * 48f + lag, 35f + towelFlap * 20f, towelFlap * 14f);
                float stretch = 1f + Mathf.Abs(towelFlap) * 0.12f;
                a.towel.localScale = new Vector3(1f + Mathf.Abs(towelFlap) * 0.05f, stretch, 1f);
            }
        }

        private void ResetReactionPose()
        {
            phase = ReactionPhase.Idle;
            reactionAge = 0f;
            reactionDuration = 0f;
            reactionIntensity = 0f;
            peakStandMeters = 0f;
            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                if (a.root == null) continue;
                a.root.SetPositionAndRotation(a.restRootPos, a.restRootRot);
                if (a.hips != null) { a.hips.localRotation = Quaternion.identity; }
                if (a.torso != null) a.torso.localRotation = Quaternion.identity;
                if (a.head != null) a.head.localRotation = Quaternion.identity;
                if (a.armL != null) a.armL.localRotation = Quaternion.Euler(-18f, 6f, 10f);
                if (a.armR != null) a.armR.localRotation = Quaternion.Euler(-18f, -6f, -10f);
                if (a.towel != null)
                {
                    a.towel.localRotation = Quaternion.Euler(8f, 0f, 0f);
                    a.towel.localScale = Vector3.one;
                }
            }
        }

        private static float SmoothEnvelope(float t)
        {
            // Attack-sustain-release shaped by smoothstep * decay.
            float attack = SmoothStep(0f, 0.18f, t);
            float release = 1f - SmoothStep(0.55f, 1f, t);
            return Mathf.Clamp01(attack * release);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutCubic(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        private static int NextSeed(int seed) => (seed * 1103515245 + 12345) & 0x7fffffff;

        private void SyncPause()
        {
            lastPaused = GrkVenueFxLifecycle.IsGameplayFrozen(liveDriver);
        }

        private void ResolveRefs()
        {
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (venueManager == null)
                venueManager = FindFirstObjectByType<VenuePresetManager>();
        }

        private void TrySubscribe()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            if (subscribedSession == liveDriver.Session && noticeSubscribed) return;
            Unsubscribe();
            subscribedSession = liveDriver.Session;
            subscribedSession.NoticePublished += HandleNotice;
            noticeSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null && noticeSubscribed)
                subscribedSession.NoticePublished -= HandleNotice;
            noticeSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (verifyForced) return;
            if (!venueEligible || !built || lastPaused) return;
            if (notice.kind != RackRushEvent.ShotResolved) return;

            bool made = notice.made || notice.points > 0;
            if (!made)
            {
                // Soft miss: brief settle only — keep exclusive overlay subtle vs AGY miss slump.
                return;
            }

            int streak = 1;
            if (liveDriver != null && liveDriver.HotHand != null)
                streak = Math.Max(1, liveDriver.HotHand.CurrentStreak);
            bool clutch = notice.points >= 5 || streak >= 3;
            TriggerMake(streak, clutch);
        }

        private GameObject CreateCapsule(Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        private GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            DestroyCollider(go);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private Material MakeLit(Color albedo, float metallic, float smooth, Color emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "GRK23_Lit" };
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smooth);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            ownedMaterials.Add(mat);
            return mat;
        }

        private void TearDownOwned()
        {
            actors.Clear();
            hasGrk30CrowdSilhouette = false;
            if (fxRoot != null)
            {
                if (Application.isPlaying) Destroy(fxRoot);
                else DestroyImmediate(fxRoot);
                fxRoot = null;
            }
            for (int i = 0; i < ownedMaterials.Count; i++) DestroyOwned(ownedMaterials[i]);
            ownedMaterials.Clear();
            jerseyPurple = jerseyGold = jerseyWarm = jerseyCream = null;
            pantsMat = skinLight = skinMid = skinDark = null;
            towelWhite = towelAccent = shoeMat = benchMat = null;
            built = false;
            phase = ReactionPhase.Idle;
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
