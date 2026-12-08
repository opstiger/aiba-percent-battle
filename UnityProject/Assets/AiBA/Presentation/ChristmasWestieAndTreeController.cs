using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-10 · Exclusive christmasEve wonders port of Web
    /// <c>src/rendering/christmas-westie.js</c> + <c>src/rendering/christmas-court.js</c>
    /// (frozen 71d3509 / v2.49.16).
    ///
    /// Fills missing wonders only (PIT-04):
    /// - Sideline West Highland White Terrier (procedural proxy; Web uses coy-westie.glb)
    /// - Giant hero tree neon bulb waves that brighten with hot-hand streak
    /// - GRK-20: crown upgraded from stacked cylinders → jagged conical pine needles + snow edges + gold star
    /// - GRK-30: gifts/cabin/westie silhouette cleanup (rounded boxes, pitched roof, oval fluff) — still procedural proxies
    /// - Bouncing gift boxes under the tree
    /// - Soft falling snow (composes intensity with GRK-03 ChristmasNight; does NOT own night cycle)
    /// - Warm lodge / fireplace window glow + chimney smoke (Web christmasWarmCabin)
    ///
    /// Night dusk→blue→night progression + TreeFill/WindowWarm base lights remain owned by
    /// <see cref="ProgressiveVenuesEvolutionController"/> (GRK-03). GRK-05 FilmicGrade exposure
    /// is left untouched. Auto-mounts when ActiveVenue is ChristmasEve.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChristmasWestieAndTreeController : MonoBehaviour
    {
        private enum WestieAction
        {
            Hidden = 0,
            Run,
            Walk,
            Idle,
            Cheer,
            Sniff,
            Leave
        }

        private static readonly Vector3[][] RoutePoints =
        {
            new[] { new Vector3(-9.2f, 0f, -18.1f), new Vector3(-7.5f, 0f, -16.3f), new Vector3(-6.35f, 0f, -13.5f), new Vector3(-4.15f, 0f, -9.35f) },
            new[] { new Vector3(11.8f, 0f, -16.3f), new Vector3(9.25f, 0f, -14.85f), new Vector3(7.15f, 0f, -12.5f), new Vector3(4.3f, 0f, -9.95f) },
            new[] { new Vector3(-12.25f, 0f, 1.10f), new Vector3(-10.7f, 0f, 0.54f), new Vector3(-8.7f, 0f, -0.11f), new Vector3(-7.5f, 0f, -1.72f) },
        };

        // christmas-court.js hero cedar for giant lit tree
        private static readonly Vector3 HeroTreeXZ = new Vector3(-8.8f, 0f, -15.7f);
        private const float HeroTreeHeight = 6.65f;
        private static readonly Vector3 CabinXZ = new Vector3(10.1f, 0f, -19.2f);

        private VenuePresetManager manager;
        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private ProgressiveVenuesEvolutionController progressive;
        private bool noticeSubscribed;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceRebuild;
        private bool built;
        private bool forceActive;
        private bool lastPaused;

        private GameObject root;
        private GameObject westieRoot;
        private Transform westieBody;
        private Transform westieHead;
        private Transform westieTail;
        private Transform westieEarL;
        private Transform westieEarR;
        private Transform westieForeL;
        private Transform westieForeR;
        private Transform westieHindL;
        private Transform westieHindR;
        private Transform westieScarf;
        private Material westieCoatMat;
        private Material westieNoseMat;

        private GameObject treeRoot;
        private readonly List<MeshRenderer> treeBulbs = new List<MeshRenderer>(72);
        private readonly List<Material> treeBulbMats = new List<Material>(72);
        private Light treeNeonFill;
        private Light treeStarLight;
        private Material treeStarMat;
        private Material treeNeedlesMat;
        private Material treeTrunkMat;
        private Material treeSnowMat;
        private Material treeWireMat;
        private int pineNeedleLayerCount;
        private bool hasPineCrownMesh;
        private bool hasGoldStarMesh;
        private bool hasGrk30GiftSilhouette;
        private bool hasGrk30CabinSilhouette;
        private bool hasGrk30WestieSilhouette;

        private readonly List<Transform> gifts = new List<Transform>(8);
        private readonly List<float> giftPhase = new List<float>(8);
        private readonly List<float> giftBaseY = new List<float>(8);
        private readonly List<Material> giftMats = new List<Material>(16);

        private ParticleSystem softSnow;
        private ParticleSystem fireSparks;
        private ParticleSystem chimneySmoke;

        private GameObject cabinRoot;
        private Light fireplaceLight;
        private Light windowWarmLight;
        private Material fireplaceGlowMat;
        private Material windowGlassMat;

        private readonly List<Material> runtimeMats = new List<Material>(64);
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>(8);

        private WestieAction westieAction = WestieAction.Hidden;
        private float westieAge;
        private float westieStateT;
        private float westieDuration = 2f;
        private float westieX = -9.2f;
        private float westieZ = -18.1f;
        private float westieY0;
        private float westieYaw;
        private float westieSpeed;
        private float westieLie;
        private float westiePhase;
        private float westieEnergy;
        private int westieRoute = -1;
        private int westieChoices;
        private Vector3 westieFrom;
        private Vector3 westieTo;
        private int cheerPulses;

        private int streak;
        private float nightRead;
        private float treePulse;
        private float clock;
        private float missionClock = -1f;

        public bool IsBuilt => built;
        public bool IsActiveForChristmas => built && root != null && root.activeSelf;
        public bool HasWestie => westieRoot != null;
        public bool HasHeroTree => treeRoot != null && treeBulbs.Count > 0;
        /// <summary>GRK-20: procedural jagged conical pine crown (not stacked cylinders).</summary>
        public bool HasUpgradedPineCrown => hasPineCrownMesh && pineNeedleLayerCount >= 8;
        public bool HasGoldStarMesh => hasGoldStarMesh;
        /// <summary>GRK-30: gifts use rounded boxes + bow loops (not flat ribbon cubes).</summary>
        public bool HasGrk30GiftSilhouette => hasGrk30GiftSilhouette && gifts.Count > 0;
        /// <summary>GRK-30: cabin uses pitched roof + tapered chimney (not stacked cubes).</summary>
        public bool HasGrk30CabinSilhouette => hasGrk30CabinSilhouette && cabinRoot != null;
        /// <summary>GRK-30: westie uses oval body + tapered muzzle fluff (not pure capsule stack).</summary>
        public bool HasGrk30WestieSilhouette => hasGrk30WestieSilhouette && westieRoot != null;
        public bool HasGrk30SilhouetteUpgrade =>
            HasUpgradedPineCrown && HasGrk30GiftSilhouette && HasGrk30CabinSilhouette && HasGrk30WestieSilhouette;
        public int PineNeedleLayerCount => pineNeedleLayerCount;
        public bool HasGifts => gifts.Count > 0;
        public bool HasSoftSnow => softSnow != null;
        public bool HasFireplaceCabin => cabinRoot != null && fireplaceLight != null;
        public int TreeBulbCount => treeBulbs.Count;
        public int GiftCount => gifts.Count;
        public float TreePulse => treePulse;
        public float NightRead => nightRead;
        public int CurrentStreak => streak;
        public string WestieActionName => westieAction.ToString();
        public bool IsNoticeSubscribed => noticeSubscribed;
        public bool IsPaused => lastPaused;
        public Vector3 WestieWorldPosition =>
            westieRoot != null ? westieRoot.transform.position : new Vector3(westieX, westieY0, westieZ);
        public Vector3 HeroTreeWorldPosition =>
            treeRoot != null ? treeRoot.transform.position : new Vector3(HeroTreeXZ.x, 0f, HeroTreeXZ.z);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<ChristmasWestieAndTreeController>() != null) return;
            var host = new GameObject("ChristmasWestieAndTreeController");
            DontDestroyOnLoad(host);
            host.AddComponent<ChristmasWestieAndTreeController>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveRefs();
            TrySubscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            ResolveRefs();
            TrySubscribe();

            VenuePresetKind active = forceActive
                ? VenuePresetKind.ChristmasEve
                : (manager != null ? manager.ActiveVenue : lastVenue);
            bool want = active == VenuePresetKind.ChristmasEve;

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
            if (missionClock >= 0f) missionClock += dt;

            ReadStreak();
            ReadNight();
            StepWestie(dt);
            StepTreeNeon(dt);
            StepGifts(dt);
            StepCabin(dt);
            StepSnow(dt);
        }

        public void ForceActivateForVerify(Transform parent = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.ChristmasEve;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
            EmergeWestieNow();
            SetStreak(0);
            treePulse = 0.35f;
            for (int i = 0; i < 16; i++) StepTime(0.05f);
        }

        public void RequestRebuild()
        {
            forceRebuild = true;
            TeardownVisuals();
            built = false;
        }

        /// <summary>GRK-22 verifier: clear force-active and hide with particle Stop/Clear.</summary>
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
            GateParticles(softSnow, !paused);
            GateParticles(fireSparks, !paused);
            GateParticles(chimneySmoke, !paused);
        }

        public void SetStreak(int value)
        {
            streak = Mathf.Max(0, value);
            // Snap pulse for verify stills; runtime eases in StepTreeNeon
            float target = StreakTarget(streak);
            treePulse = Mathf.Max(treePulse, target);
        }

        public void EmergeWestieNow()
        {
            if (!built) EnsureBuiltAndShow();
            westieRoute = 0;
            BeginRunAlongRoute(0);
            westieEnergy = 0.85f;
            if (westieRoot != null) westieRoot.SetActive(true);
        }

        public void PoseWestieCheer()
        {
            if (!built) EnsureBuiltAndShow();
            if (westieRoot != null) westieRoot.SetActive(true);
            westieAction = WestieAction.Cheer;
            westieStateT = 0f;
            westieDuration = 2.4f;
            westieEnergy = 1f;
            westieLie = 0f;
            westieX = -6.2f;
            westieZ = -12.8f;
            westieYaw = 0.35f;
            ApplyWestiePose(0f);
            cheerPulses++;
        }

        public void PoseWestieRun()
        {
            if (!built) EnsureBuiltAndShow();
            BeginRunAlongRoute(westieRoute >= 0 ? westieRoute : 0);
            westieStateT = westieDuration * 0.45f;
            ApplyWestiePose(0.02f);
        }

        public void StepTime(float dt)
        {
            if (!built) return;
            clock += dt;
            ReadNight();
            StepWestie(dt);
            StepTreeNeon(dt);
            StepGifts(dt);
            StepCabin(dt);
            StepSnow(dt);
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
            // GRK-22: deactivate + Stop/Clear residual particles / lights (no leftover FX on next venue)
            GrkVenueFxLifecycle.HideRoot(root);
            forceActive = false;
        }

        private void ResolveRefs()
        {
            if (manager == null) manager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (progressive == null) progressive = FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
        }

        private void SyncPause()
        {
            // PIT-02
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) SetPaused(paused);
        }

        private void ReadStreak()
        {
            if (liveDriver != null && liveDriver.HotHand != null)
                streak = liveDriver.HotHand.CurrentStreak;
            else if (liveDriver != null && liveDriver.Session != null)
                streak = liveDriver.Session.CurrentStreak;
        }

        private void ReadNight()
        {
            // Compose with GRK-03; do not invent a second night-cycle controller (PIT-04)
            if (progressive != null && progressive.isActiveAndEnabled)
                nightRead = progressive.ChristmasNight;
            else
                nightRead = Mathf.Clamp01(0.55f + 0.15f * Mathf.Sin(clock * 0.05f));
        }

        private static float StreakTarget(int s)
        {
            if (s >= 8) return 1.20f;
            if (s >= 5) return 0.95f;
            if (s >= 3) return 0.70f;
            if (s >= 1) return 0.48f;
            return 0.32f;
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            root = new GameObject("GRK10_ChristmasWestieTreeRoot");
            if (parent != null) root.transform.SetParent(parent, false);
            else DontDestroyOnLoad(root);

            BuildHeroTree();
            BuildGifts();
            BuildWestie();
            BuildWarmCabin();
            BuildSoftSnow();

            built = true;
            Debug.Log(
                $"[GRK-10] christmas wonders built: westie={(HasWestie ? 1 : 0)} tree={TreeBulbCount} " +
                $"gifts={GiftCount} snow={(HasSoftSnow ? 1 : 0)} cabin={(HasFireplaceCabin ? 1 : 0)}");
        }

        private void BuildHeroTree()
        {
            treeRoot = new GameObject("GRK10_HeroChristmasTree");
            treeRoot.transform.SetParent(root.transform, false);
            treeRoot.transform.position = new Vector3(HeroTreeXZ.x, 0f, HeroTreeXZ.z);

            pineNeedleLayerCount = 0;
            hasPineCrownMesh = false;
            hasGoldStarMesh = false;
            hasGrk30GiftSilhouette = false;
            hasGrk30CabinSilhouette = false;
            hasGrk30WestieSilhouette = false;

            treeTrunkMat = NewStdMat(new Color(0.32f, 0.22f, 0.14f), 0.05f, 0.92f);
            // Deep fir green / snow — exclusive Cull Off pine shader (thin sprig quads)
            treeNeedlesMat = NewPineMat(new Color(0.16f, 0.34f, 0.24f), 0.08f);
            treeSnowMat = NewPineMat(new Color(0.86f, 0.90f, 0.95f), 0.05f);
            treeWireMat = NewStdMat(new Color(0.14f, 0.18f, 0.15f), 0.05f, 0.85f);

            // Trunk (kept as cylinder; crown is the GRK-20 upgrade target)
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "TreeTrunk";
            DestroyCollider(trunk);
            trunk.transform.SetParent(treeRoot.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            trunk.transform.localScale = new Vector3(0.26f, 1.05f, 0.26f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = treeTrunkMat;

            // GRK-20: layered jagged conical pine-needle foliage + snow edges
            // (replaces previous 5–6 stacked green cylinders that Marvis flagged)
            const int layers = 16;
            pineNeedleLayerCount = layers;
            Mesh foliageMesh = BuildJaggedPineCrownMesh(
                layers, HeroTreeHeight, baseRadius: 2.42f, tipRadius: 0.16f,
                crownBaseY: 1.05f, snowCap: false, seed: 20261207);
            Mesh snowMesh = BuildJaggedPineCrownMesh(
                layers, HeroTreeHeight, baseRadius: 2.45f, tipRadius: 0.18f,
                crownBaseY: 1.05f, snowCap: true, seed: 20261207);

            var foliageGo = new GameObject("TreePineNeedles_GRK20");
            foliageGo.transform.SetParent(treeRoot.transform, false);
            var foliageMf = foliageGo.AddComponent<MeshFilter>();
            foliageMf.sharedMesh = foliageMesh;
            var foliageMr = foliageGo.AddComponent<MeshRenderer>();
            foliageMr.sharedMaterial = treeNeedlesMat;
            foliageMr.shadowCastingMode = ShadowCastingMode.On;
            hasPineCrownMesh = foliageMesh != null && foliageMesh.vertexCount > 32;

            var snowGo = new GameObject("TreePineSnowEdges_GRK20");
            snowGo.transform.SetParent(treeRoot.transform, false);
            snowGo.transform.localPosition = new Vector3(0f, 0.012f, 0f); // slight lift to avoid z-fight
            var snowMf = snowGo.AddComponent<MeshFilter>();
            snowMf.sharedMesh = snowMesh;
            var snowMr = snowGo.AddComponent<MeshRenderer>();
            snowMr.sharedMaterial = treeSnowMat;
            snowMr.shadowCastingMode = ShadowCastingMode.Off;

            // Glowing gold 5-point star (was a plain sphere)
            Mesh starMesh = BuildGoldStarMesh(outerR: 0.34f, innerR: 0.135f, depth: 0.06f);
            var star = new GameObject("TreeStar_GRK20");
            star.transform.SetParent(treeRoot.transform, false);
            star.transform.localPosition = new Vector3(0.12f, HeroTreeHeight + 0.22f, -0.02f);
            star.transform.localRotation = Quaternion.Euler(-12f, 22f, 0f);
            var starMf = star.AddComponent<MeshFilter>();
            starMf.sharedMesh = starMesh;
            // Emissive gold base (reads even if additive path washes) + glow overlay
            treeStarMat = NewStdMat(new Color(1.0f, 0.72f, 0.18f), 0.55f, 0.25f);
            if (treeStarMat.HasProperty("_EmissionColor"))
            {
                treeStarMat.EnableKeyword("_EMISSION");
                treeStarMat.SetColor("_EmissionColor", new Color(2.4f, 1.35f, 0.28f));
            }
            var starMr = star.AddComponent<MeshRenderer>();
            starMr.sharedMaterial = treeStarMat;
            starMr.shadowCastingMode = ShadowCastingMode.Off;
            hasGoldStarMesh = starMesh != null && starMesh.vertexCount >= 10;

            var starHalo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            starHalo.name = "TreeStarGlowHalo_GRK20";
            DestroyCollider(starHalo);
            starHalo.transform.SetParent(star.transform, false);
            starHalo.transform.localPosition = Vector3.zero;
            starHalo.transform.localScale = Vector3.one * 0.72f;
            var haloMat = NewGlowMat(new Color(2.2f, 1.1f, 0.28f, 0.85f));
            var haloMr = starHalo.GetComponent<MeshRenderer>();
            haloMr.sharedMaterial = haloMat;
            haloMr.shadowCastingMode = ShadowCastingMode.Off;

            treeStarLight = star.AddComponent<Light>();
            treeStarLight.type = LightType.Point;
            treeStarLight.color = new Color(1f, 0.78f, 0.35f);
            treeStarLight.intensity = 3.4f;
            treeStarLight.range = 7.2f;

            // Spiral neon wire + bulbs hugging the conical silhouette
            treeBulbs.Clear();
            treeBulbMats.Clear();
            Color[] palette =
            {
                new Color(2.4f, 0.55f, 0.22f),
                new Color(0.35f, 2.1f, 0.55f),
                new Color(0.35f, 0.75f, 2.4f),
                new Color(2.3f, 1.55f, 0.25f),
                new Color(2.2f, 0.35f, 1.1f),
            };
            const int spiralSteps = 132;
            for (int i = 0; i <= spiralSteps; i++)
            {
                float f = i / (float)spiralSteps;
                float y = 0.95f + f * 5.45f;
                float ang = i * 0.247f;
                // Conical span with mild oval (matches web tip path); slightly outside needles
                float span = 1.72f * Mathf.Pow(1f - f, 0.79f) + 0.08f;
                Vector3 tip = new Vector3(Mathf.Cos(ang) * span, y, Mathf.Sin(ang) * span * 0.87f);

                // Dark wire beads every step (reads as spiral cord)
                if (i % 3 == 0)
                {
                    var bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bead.name = "TreeWire_" + i;
                    DestroyCollider(bead);
                    bead.transform.SetParent(treeRoot.transform, false);
                    bead.transform.localPosition = tip;
                    bead.transform.localScale = Vector3.one * 0.028f;
                    var bmr = bead.GetComponent<MeshRenderer>();
                    bmr.sharedMaterial = treeWireMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                }

                // Lit bulbs every other step (~66)
                if (i % 2 == 0)
                {
                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bulb.name = "TreeBulb_" + (i / 2);
                    DestroyCollider(bulb);
                    bulb.transform.SetParent(treeRoot.transform, false);
                    // nest bulbs just outside the needle tips
                    bulb.transform.localPosition = tip * 1.02f + new Vector3(0f, 0.01f, 0f);
                    float sz = 0.047f * (0.78f + (i * 0.017f % 0.42f));
                    bulb.transform.localScale = Vector3.one * (sz * 2.15f);
                    var mat = NewGlowMat(palette[(i / 2) % palette.Length]);
                    var mr = bulb.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    treeBulbs.Add(mr);
                    treeBulbMats.Add(mat);
                }
            }

            // Ornaments sit on the same spiral, slightly dropped
            for (int i = 0; i < 18; i++)
            {
                int idx = i * 7 + 3;
                float f = idx / (float)spiralSteps;
                float y = 0.95f + f * 5.45f - 0.13f;
                float ang = idx * 0.247f;
                float span = 1.72f * Mathf.Pow(1f - Mathf.Clamp01(f), 0.79f) + 0.08f;
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Ornament_" + i;
                DestroyCollider(orb);
                orb.transform.SetParent(treeRoot.transform, false);
                orb.transform.localPosition = new Vector3(Mathf.Cos(ang) * span, y, Mathf.Sin(ang) * span * 0.87f);
                orb.transform.localScale = Vector3.one * (i % 3 == 0 ? 0.18f : 0.22f);
                Color c = i % 3 == 0
                    ? new Color(0.77f, 0.60f, 0.33f)
                    : new Color(0.62f, 0.19f, 0.26f);
                orb.GetComponent<MeshRenderer>().sharedMaterial = NewStdMat(c, 0.35f, 0.28f);
            }

            var fillGo = new GameObject("TreeNeonFill");
            fillGo.transform.SetParent(treeRoot.transform, false);
            fillGo.transform.localPosition = new Vector3(0.14f, 1.52f, 1.29f);
            treeNeonFill = fillGo.AddComponent<Light>();
            treeNeonFill.type = LightType.Point;
            treeNeonFill.color = new Color(1f, 0.64f, 0.32f);
            treeNeonFill.intensity = 4.2f;
            treeNeonFill.range = 9f;
        }

        private void BuildGifts()
        {
            gifts.Clear();
            giftPhase.Clear();
            giftBaseY.Clear();
            hasGrk30GiftSilhouette = false;
            System.Random rng = new System.Random(20261207);
            Color[] papers =
            {
                new Color(0.60f, 0.15f, 0.22f),
                new Color(0.22f, 0.36f, 0.31f),
                new Color(0.62f, 0.33f, 0.17f),
            };
            Mesh boxMesh = Grk30ProceduralSilhouette.RoundedBox(1f, 1f, 1f, 0.12f, 2, runtimeMeshes);
            Mesh bowMesh = Grk30ProceduralSilhouette.BowLoop(0.22f, 0.045f, 14, 6, runtimeMeshes);
            for (int i = 0; i < 7; i++)
            {
                float px = HeroTreeXZ.x + ((float)rng.NextDouble() - 0.5f) * 2.7f;
                float pz = HeroTreeXZ.z + (float)rng.NextDouble() * 1.7f;
                float by = 0.19f;
                float sx = 0.42f * 1.55f;
                float sy = 0.32f * (1.4f + (i % 3) * 0.21f);
                float sz = 0.42f * 1.58f;

                var box = new GameObject("Gift_" + i + "_GRK30");
                box.transform.SetParent(root.transform, false);
                box.transform.position = new Vector3(px, by, pz);
                box.transform.localScale = new Vector3(sx, sy, sz);
                box.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 34f, 0f);
                var mf = box.AddComponent<MeshFilter>();
                mf.sharedMesh = boxMesh;
                var paper = NewStdMat(papers[i % papers.Length], 0.08f, 0.42f);
                var mr = box.AddComponent<MeshRenderer>();
                mr.sharedMaterial = paper;
                mr.shadowCastingMode = ShadowCastingMode.On;
                giftMats.Add(paper);

                var ribbonMat = NewStdMat(new Color(0.85f, 0.72f, 0.28f), 0.35f, 0.28f);
                giftMats.Add(ribbonMat);
                // Cross ribbon bands (thin rounded boxes on top face)
                for (int r = 0; r < 2; r++)
                {
                    var rib = new GameObject("Ribbon_" + i + "_" + r + "_GRK30");
                    rib.transform.SetParent(box.transform, false);
                    rib.transform.localPosition = new Vector3(0f, 0.52f, 0f);
                    rib.transform.localScale = r == 0
                        ? new Vector3(1.02f, 0.07f, 0.16f)
                        : new Vector3(0.16f, 0.07f, 1.02f);
                    var rmf = rib.AddComponent<MeshFilter>();
                    rmf.sharedMesh = boxMesh;
                    var rmr = rib.AddComponent<MeshRenderer>();
                    rmr.sharedMaterial = ribbonMat;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                }

                // Bow loops on top (two overlapping rings) — kills flat ribbon-cube silhouette
                for (int b = 0; b < 2; b++)
                {
                    var bow = new GameObject("GiftBow_" + i + "_" + b + "_GRK30");
                    bow.transform.SetParent(box.transform, false);
                    bow.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                    bow.transform.localRotation = Quaternion.Euler(90f, b * 90f, 0f);
                    bow.transform.localScale = new Vector3(0.55f / sx, 0.55f / sy, 0.55f / sz);
                    var bmf = bow.AddComponent<MeshFilter>();
                    bmf.sharedMesh = bowMesh;
                    var bmr = bow.AddComponent<MeshRenderer>();
                    bmr.sharedMaterial = ribbonMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                }

                gifts.Add(box.transform);
                giftPhase.Add((float)rng.NextDouble() * Mathf.PI * 2f);
                giftBaseY.Add(by);
            }
            hasGrk30GiftSilhouette = gifts.Count >= 5;
        }

        private void BuildWestie()
        {
            hasGrk30WestieSilhouette = false;
            westieCoatMat = NewStdMat(new Color(0.93f, 0.92f, 0.90f), 0.02f, 0.72f);
            westieNoseMat = NewStdMat(new Color(0.08f, 0.07f, 0.07f), 0.15f, 0.45f);
            Mesh oval = Grk30ProceduralSilhouette.OvalBody(0.5f, 0.5f, 0.5f, 12, 8, runtimeMeshes);

            westieRoot = new GameObject("GRK10_ChristmasWestie");
            westieRoot.transform.SetParent(root.transform, false);
            westieY0 = 0.02f;
            westieRoot.transform.position = new Vector3(westieX, westieY0, westieZ);

            // GRK-30: oval body + fluff layers instead of a lone capsule stack
            westieBody = MakeMeshPart(westieRoot.transform, "WestieBody_GRK30", oval,
                new Vector3(0f, 0.18f, 0f), new Vector3(0.22f, 0.15f, 0.34f), Quaternion.Euler(8f, 0f, 0f), westieCoatMat);
            MakeMeshPart(westieBody, "WestieChestFluff_GRK30", oval,
                new Vector3(0f, 0.02f, 0.10f), new Vector3(0.18f, 0.14f, 0.16f), Quaternion.identity, westieCoatMat);
            MakeMeshPart(westieBody, "WestieRumpFluff_GRK30", oval,
                new Vector3(0f, 0.04f, -0.12f), new Vector3(0.20f, 0.16f, 0.16f), Quaternion.identity, westieCoatMat);

            westieHead = MakeMeshPart(westieRoot.transform, "WestieHead_GRK30", oval,
                new Vector3(0f, 0.26f, 0.24f), new Vector3(0.17f, 0.15f, 0.18f), Quaternion.identity, westieCoatMat);
            MakeMeshPart(westieHead, "WestieMuzzle_GRK30", oval,
                new Vector3(0f, -0.01f, 0.10f), new Vector3(0.09f, 0.07f, 0.11f), Quaternion.identity, westieCoatMat);
            MakePart(westieHead, "WestieNose", PrimitiveType.Sphere,
                new Vector3(0f, -0.01f, 0.15f), new Vector3(0.045f, 0.035f, 0.05f), Quaternion.identity, westieNoseMat);
            westieEarL = MakeMeshPart(westieHead, "EarL_GRK30", oval,
                new Vector3(-0.08f, 0.07f, -0.02f), new Vector3(0.055f, 0.07f, 0.035f), Quaternion.Euler(12f, 0f, -22f), westieCoatMat);
            westieEarR = MakeMeshPart(westieHead, "EarR_GRK30", oval,
                new Vector3(0.08f, 0.07f, -0.02f), new Vector3(0.055f, 0.07f, 0.035f), Quaternion.Euler(12f, 0f, 22f), westieCoatMat);

            westieForeL = MakePart(westieRoot.transform, "ForeL", PrimitiveType.Capsule,
                new Vector3(-0.07f, 0.08f, 0.10f), new Vector3(0.05f, 0.09f, 0.05f), Quaternion.identity, westieCoatMat);
            westieForeR = MakePart(westieRoot.transform, "ForeR", PrimitiveType.Capsule,
                new Vector3(0.07f, 0.08f, 0.10f), new Vector3(0.05f, 0.09f, 0.05f), Quaternion.identity, westieCoatMat);
            westieHindL = MakePart(westieRoot.transform, "HindL", PrimitiveType.Capsule,
                new Vector3(-0.08f, 0.09f, -0.12f), new Vector3(0.055f, 0.10f, 0.055f), Quaternion.identity, westieCoatMat);
            westieHindR = MakePart(westieRoot.transform, "HindR", PrimitiveType.Capsule,
                new Vector3(0.08f, 0.09f, -0.12f), new Vector3(0.055f, 0.10f, 0.055f), Quaternion.identity, westieCoatMat);

            westieTail = MakePart(westieRoot.transform, "WestieTail", PrimitiveType.Capsule,
                new Vector3(0f, 0.18f, -0.22f), new Vector3(0.05f, 0.08f, 0.05f), Quaternion.Euler(55f, 0f, 0f), westieCoatMat);

            westieScarf = MakePart(westieRoot.transform, "WestieScarf", PrimitiveType.Cylinder,
                new Vector3(0f, 0.22f, 0.18f), new Vector3(0.16f, 0.03f, 0.16f), Quaternion.Euler(90f, 0f, 0f),
                NewStdMat(new Color(0.72f, 0.12f, 0.16f), 0.05f, 0.55f));
            MakePart(westieHead, "EyeL", PrimitiveType.Sphere,
                new Vector3(-0.045f, 0.02f, 0.08f), new Vector3(0.03f, 0.03f, 0.03f), Quaternion.identity, westieNoseMat);
            MakePart(westieHead, "EyeR", PrimitiveType.Sphere,
                new Vector3(0.045f, 0.02f, 0.08f), new Vector3(0.03f, 0.03f, 0.03f), Quaternion.identity, westieNoseMat);

            hasGrk30WestieSilhouette = westieBody != null && westieHead != null;
        }

        private void BuildWarmCabin()
        {
            hasGrk30CabinSilhouette = false;
            cabinRoot = new GameObject("GRK10_WarmCabin");
            cabinRoot.transform.SetParent(root.transform, false);
            cabinRoot.transform.position = new Vector3(CabinXZ.x, 0f, CabinXZ.z);
            cabinRoot.transform.rotation = Quaternion.Euler(0f, -0.18f * Mathf.Rad2Deg, 0f);

            var wood = NewStdMat(new Color(0.38f, 0.26f, 0.16f), 0.08f, 0.78f);
            var roof = NewStdMat(new Color(0.22f, 0.20f, 0.22f), 0.12f, 0.62f);
            var snowCap = NewStdMat(new Color(0.86f, 0.90f, 0.95f), 0.02f, 0.88f);
            Mesh roundBox = Grk30ProceduralSilhouette.RoundedBox(1f, 1f, 1f, 0.06f, 2, runtimeMeshes);
            Mesh pitched = Grk30ProceduralSilhouette.PitchedRoof(1f, 0.55f, 1f, 0.08f, runtimeMeshes);
            Mesh chimney = Grk30ProceduralSilhouette.TaperedChimney(0.5f, 0.38f, 1f, 10, runtimeMeshes);

            // Lodge body — rounded box + porch plinth (3-part silhouette vs bare cube)
            var plinth = new GameObject("LodgePlinth_GRK30");
            plinth.transform.SetParent(cabinRoot.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.18f, 0.15f);
            plinth.transform.localScale = new Vector3(4.5f, 0.36f, 3.7f);
            plinth.AddComponent<MeshFilter>().sharedMesh = roundBox;
            var pmr = plinth.AddComponent<MeshRenderer>();
            pmr.sharedMaterial = NewStdMat(new Color(0.30f, 0.22f, 0.15f), 0.05f, 0.9f);
            pmr.shadowCastingMode = ShadowCastingMode.On;

            var body = new GameObject("LodgeBody_GRK30");
            body.transform.SetParent(cabinRoot.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            body.transform.localScale = new Vector3(4.2f, 2.5f, 3.4f);
            body.AddComponent<MeshFilter>().sharedMesh = roundBox;
            var bmr = body.AddComponent<MeshRenderer>();
            bmr.sharedMaterial = wood;
            bmr.shadowCastingMode = ShadowCastingMode.On;

            // Door recess (dark inset) + eaves board for mid-silhouette break
            var door = new GameObject("LodgeDoor_GRK30");
            door.transform.SetParent(cabinRoot.transform, false);
            door.transform.localPosition = new Vector3(-1.1f, 0.95f, 1.72f);
            door.transform.localScale = new Vector3(0.85f, 1.55f, 0.08f);
            door.AddComponent<MeshFilter>().sharedMesh = roundBox;
            var dmr = door.AddComponent<MeshRenderer>();
            dmr.sharedMaterial = NewStdMat(new Color(0.18f, 0.12f, 0.08f), 0.05f, 0.7f);
            dmr.shadowCastingMode = ShadowCastingMode.Off;

            var roofGo = new GameObject("LodgeRoof_GRK30");
            roofGo.transform.SetParent(cabinRoot.transform, false);
            roofGo.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            roofGo.transform.localScale = new Vector3(4.9f, 1.55f, 3.95f);
            roofGo.AddComponent<MeshFilter>().sharedMesh = pitched;
            var rmr = roofGo.AddComponent<MeshRenderer>();
            rmr.sharedMaterial = roof;
            rmr.shadowCastingMode = ShadowCastingMode.On;

            var snow = new GameObject("RoofSnow_GRK30");
            snow.transform.SetParent(cabinRoot.transform, false);
            snow.transform.localPosition = new Vector3(0f, 2.62f, 0f);
            snow.transform.localScale = new Vector3(5.05f, 1.62f, 4.08f);
            snow.AddComponent<MeshFilter>().sharedMesh = pitched;
            var smr = snow.AddComponent<MeshRenderer>();
            smr.sharedMaterial = snowCap;
            smr.shadowCastingMode = ShadowCastingMode.Off;

            // Fireplace window glow (front)
            windowGlassMat = NewGlowMat(new Color(2.13f, 0.76f, 0.13f, 1f));
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "FireplaceWindow";
            DestroyCollider(glass);
            glass.transform.SetParent(cabinRoot.transform, false);
            glass.transform.localPosition = new Vector3(0.55f, 1.35f, 1.72f);
            glass.transform.localScale = new Vector3(1.15f, 0.95f, 1f);
            var gmr = glass.GetComponent<MeshRenderer>();
            gmr.sharedMaterial = windowGlassMat;
            gmr.shadowCastingMode = ShadowCastingMode.Off;

            // Window frame (thin rounded strip)
            var frame = new GameObject("WindowFrame_GRK30");
            frame.transform.SetParent(cabinRoot.transform, false);
            frame.transform.localPosition = new Vector3(0.55f, 1.35f, 1.705f);
            frame.transform.localScale = new Vector3(1.28f, 1.08f, 0.06f);
            frame.AddComponent<MeshFilter>().sharedMesh = roundBox;
            var fmr = frame.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = NewStdMat(new Color(0.25f, 0.18f, 0.12f), 0.05f, 0.8f);
            fmr.shadowCastingMode = ShadowCastingMode.Off;

            fireplaceGlowMat = NewGlowMat(new Color(2.4f, 0.55f, 0.12f, 0.9f));
            var hearth = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hearth.name = "HearthGlow";
            DestroyCollider(hearth);
            hearth.transform.SetParent(cabinRoot.transform, false);
            hearth.transform.localPosition = new Vector3(0.55f, 0.55f, 1.71f);
            hearth.transform.localScale = new Vector3(0.75f, 0.55f, 1f);
            var hmr = hearth.GetComponent<MeshRenderer>();
            hmr.sharedMaterial = fireplaceGlowMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;

            var winGo = new GameObject("WindowWarm");
            winGo.transform.SetParent(cabinRoot.transform, false);
            winGo.transform.localPosition = new Vector3(0.55f, 1.35f, 2.32f);
            windowWarmLight = winGo.AddComponent<Light>();
            windowWarmLight.type = LightType.Point;
            windowWarmLight.color = new Color(1f, 0.60f, 0.32f);
            windowWarmLight.intensity = 8f;
            windowWarmLight.range = 7f;

            var fireGo = new GameObject("FireplacePoint");
            fireGo.transform.SetParent(cabinRoot.transform, false);
            fireGo.transform.localPosition = new Vector3(0.55f, 0.55f, 1.55f);
            fireplaceLight = fireGo.AddComponent<Light>();
            fireplaceLight.type = LightType.Point;
            fireplaceLight.color = new Color(1f, 0.45f, 0.12f);
            fireplaceLight.intensity = 3.5f;
            fireplaceLight.range = 4.5f;

            // Tapered chimney (was a cube stack)
            var chim = new GameObject("Chimney_GRK30");
            chim.transform.SetParent(cabinRoot.transform, false);
            chim.transform.localPosition = new Vector3(1.41f, 3.05f, -0.31f);
            chim.transform.localScale = new Vector3(0.55f, 1.55f, 0.55f);
            chim.AddComponent<MeshFilter>().sharedMesh = chimney;
            var cmr = chim.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = wood;
            cmr.shadowCastingMode = ShadowCastingMode.On;

            chimneySmoke = BuildSmokePs("ChimneySmoke", fireGo.transform.parent);
            chimneySmoke.transform.localPosition = new Vector3(1.41f, 4.75f, -0.31f);

            fireSparks = BuildFireSparksPs("FireSparks", fireGo.transform);
            hasGrk30CabinSilhouette = true;
        }

        private void BuildSoftSnow()
        {
            var go = new GameObject("GRK10_SoftFallingSnow");
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(0f, 8f, -8f);
            softSnow = go.AddComponent<ParticleSystem>();
            var main = softSnow.main;
            main.loop = true;
            main.startLifetime = 7.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // PIT-01 Color32
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color32(220, 235, 255, 200),
                new Color32(255, 230, 200, 230));

            var emission = softSnow.emission;
            emission.rateOverTime = 55f;

            var shape = softSnow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 40f);

            var vel = softSnow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            var col = softSnow.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.92f, 0.82f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewParticleMat(new Color(0.90f, 0.94f, 1f, 0.75f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            softSnow.Play(true);
        }

        private ParticleSystem BuildSmokePs(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 3.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.maxParticles = 48;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color32(178, 184, 204, 115));
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.08f;
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            vol.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewParticleMat(new Color(0.68f, 0.70f, 0.78f, 0.4f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        private ParticleSystem BuildFireSparksPs(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.7f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.maxParticles = 40;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color32(255, 140, 38, 255));
            var emission = ps.emission;
            emission.rateOverTime = 14f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.12f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = NewParticleMat(new Color(1f, 0.55f, 0.12f, 1f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        private void BeginRunAlongRoute(int slot)
        {
            westieRoute = Mathf.Clamp(slot, 0, RoutePoints.Length - 1);
            var pts = RoutePoints[westieRoute];
            westieFrom = pts[0];
            westieTo = pts[pts.Length - 1];
            westieX = westieFrom.x;
            westieZ = westieFrom.z;
            Vector3 dir = westieTo - westieFrom;
            westieYaw = Mathf.Atan2(dir.x, dir.z);
            westieAction = WestieAction.Run;
            westieStateT = 0f;
            float dist = dir.magnitude;
            float speed = 2.35f;
            westieDuration = Mathf.Max(1.2f, dist / speed);
            westieSpeed = speed;
            westieLie = 0f;
            if (westieRoot != null) westieRoot.SetActive(true);
        }

        private void StepWestie(float dt)
        {
            if (westieRoot == null) return;
            westieAge += dt;
            westieStateT += dt;

            if (westieAction == WestieAction.Hidden)
            {
                if (westieStateT >= westieDuration)
                {
                    westieRoute = (westieRoute + 1 + (streak > 0 ? 1 : 0)) % RoutePoints.Length;
                    if (westieRoute < 0) westieRoute = 0;
                    BeginRunAlongRoute(westieRoute);
                }
                return;
            }

            if (westieAction == WestieAction.Run || westieAction == WestieAction.Walk || westieAction == WestieAction.Leave)
            {
                float u = Mathf.Clamp01(westieStateT / Mathf.Max(0.01f, westieDuration));
                // Ease in/out like Web path follow
                float e = u + 0.17f * u * (1f - u);
                Vector3 p = Vector3.Lerp(westieFrom, westieTo, e);
                // Multi-segment Catmull-ish via mid points when available
                var pts = RoutePoints[Mathf.Clamp(westieRoute, 0, RoutePoints.Length - 1)];
                if (pts.Length >= 4)
                {
                    float t = e * (pts.Length - 1);
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(t), 0, pts.Length - 2);
                    float f = t - i0;
                    p = Vector3.Lerp(pts[i0], pts[i0 + 1], f);
                    Vector3 d = pts[Mathf.Min(i0 + 1, pts.Length - 1)] - pts[i0];
                    if (d.sqrMagnitude > 1e-6f) westieYaw = Mathf.Atan2(d.x, d.z);
                }
                westieX = p.x;
                westieZ = p.z;
                westieSpeed = westieAction == WestieAction.Walk ? 1.1f : 2.4f;
                westiePhase += dt * westieSpeed * 2.2f;
                if (westieStateT >= westieDuration)
                {
                    if (westieAction == WestieAction.Leave)
                    {
                        westieRoot.SetActive(false);
                        westieAction = WestieAction.Hidden;
                        westieStateT = 0f;
                        westieDuration = 8f + (streak % 5);
                        return;
                    }
                    // Cheer on streak, else idle/sniff
                    if (streak >= 3 || westieEnergy > 0.7f)
                    {
                        westieAction = WestieAction.Cheer;
                        westieDuration = 2.2f;
                        westieEnergy = 1f;
                        cheerPulses++;
                    }
                    else
                    {
                        westieAction = WestieAction.Idle;
                        westieDuration = 1.8f + (westieChoices % 3) * 0.4f;
                    }
                    westieStateT = 0f;
                    westieChoices++;
                }
            }
            else if (westieAction == WestieAction.Cheer)
            {
                westieEnergy = Mathf.Clamp01(westieEnergy);
                westiePhase += dt * 6f;
                if (westieStateT >= westieDuration)
                {
                    westieAction = WestieAction.Walk;
                    westieFrom = new Vector3(westieX, 0f, westieZ);
                    westieTo = westieFrom + new Vector3(
                        Mathf.Clamp(-westieX * 0.15f + 0.8f, -1.5f, 1.5f),
                        0f,
                        0.9f);
                    westieDuration = 2.0f;
                    westieStateT = 0f;
                }
            }
            else if (westieAction == WestieAction.Idle || westieAction == WestieAction.Sniff)
            {
                westiePhase += dt * 1.2f;
                if (westieStateT >= westieDuration)
                {
                    if (westieChoices >= 5)
                    {
                        westieAction = WestieAction.Leave;
                        westieFrom = new Vector3(westieX, 0f, westieZ);
                        var pts = RoutePoints[Mathf.Clamp(westieRoute, 0, RoutePoints.Length - 1)];
                        westieTo = pts[0];
                        westieDuration = 2.4f;
                        westieStateT = 0f;
                        westieChoices = 0;
                    }
                    else if (westieChoices % 2 == 0)
                    {
                        westieAction = WestieAction.Walk;
                        westieFrom = new Vector3(westieX, 0f, westieZ);
                        westieTo = westieFrom + new Vector3(
                            Mathf.Sin(westieAge) * 1.4f,
                            0f,
                            Mathf.Cos(westieAge * 0.7f) * 0.9f);
                        westieDuration = 2.1f;
                        westieStateT = 0f;
                    }
                    else
                    {
                        westieAction = WestieAction.Sniff;
                        westieDuration = 1.5f;
                        westieStateT = 0f;
                        westieChoices++;
                    }
                }
            }

            ApplyWestiePose(dt);
        }

        private void ApplyWestiePose(float dt)
        {
            if (westieRoot == null) return;
            float bob = westieAction == WestieAction.Cheer
                ? Mathf.Abs(Mathf.Sin(westiePhase)) * 0.08f
                : (westieAction == WestieAction.Run || westieAction == WestieAction.Walk
                    ? Mathf.Abs(Mathf.Sin(westiePhase)) * 0.03f
                    : 0f);
            westieRoot.transform.position = new Vector3(westieX, westieY0 + bob, westieZ);
            westieRoot.transform.rotation = Quaternion.Euler(0f, westieYaw * Mathf.Rad2Deg, 0f);

            if (westieAction == WestieAction.Sniff) westieLie = Mathf.MoveTowards(westieLie, 0.55f, Mathf.Max(0.01f, dt) * 1.2f);
            else westieLie = Mathf.MoveTowards(westieLie, 0f, Mathf.Max(0.01f, dt) * 1.6f);

            if (westieBody != null)
            {
                float pitch = westieAction == WestieAction.Sniff ? 18f : (westieAction == WestieAction.Cheer ? -8f : 0f);
                pitch += westieLie * 12f;
                westieBody.localRotation = Quaternion.Euler(90f + pitch, 0f, 0f);
                westieBody.localPosition = new Vector3(0f, 0.18f - westieLie * 0.06f, 0f);
            }
            if (westieHead != null)
            {
                float hy = westieAction == WestieAction.Cheer ? Mathf.Sin(westiePhase * 1.3f) * 18f : Mathf.Sin(westieAge * 1.1f) * 6f;
                float hp = westieAction == WestieAction.Sniff ? 22f : (westieAction == WestieAction.Cheer ? -12f : 0f);
                westieHead.localRotation = Quaternion.Euler(hp, hy, 0f);
            }
            if (westieTail != null)
                westieTail.localRotation = Quaternion.Euler(35f, Mathf.Sin(westiePhase * 2.2f) * 25f, 0f);

            // Simple gait
            float swing = (westieAction == WestieAction.Run || westieAction == WestieAction.Walk)
                ? Mathf.Sin(westiePhase) * 22f
                : (westieAction == WestieAction.Cheer ? Mathf.Sin(westiePhase * 2f) * 12f : 0f);
            if (westieForeL != null) westieForeL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (westieForeR != null) westieForeR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (westieHindL != null) westieHindL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (westieHindR != null) westieHindR.localRotation = Quaternion.Euler(swing, 0f, 0f);

            if (westieAction == WestieAction.Cheer && westieEarL != null)
            {
                float flick = Mathf.Sin(westiePhase * 3f) * 15f;
                westieEarL.localRotation = Quaternion.Euler(0f, 0f, -8f + flick);
                westieEarR.localRotation = Quaternion.Euler(0f, 0f, 8f - flick);
            }
        }

        private void StepTreeNeon(float dt)
        {
            float target = StreakTarget(streak);
            // Night from GRK-03 boosts base; streak drives neon wave (task: 随连中点亮)
            float nightBoost = Mathf.Lerp(0.75f, 1.35f, nightRead);
            treePulse = Mathf.MoveTowards(treePulse, target, dt * 1.15f);
            float twinkle = 1f + 0.044f * Mathf.Sin(clock * 1.6f) + 0.029f * Mathf.Sin(clock * 4.37f);
            float wave = 0.55f + 0.45f * Mathf.Sin(clock * (1.1f + treePulse * 1.8f));

            for (int i = 0; i < treeBulbMats.Count; i++)
            {
                var mat = treeBulbMats[i];
                if (mat == null) continue;
                float phase = (i / (float)Mathf.Max(1, treeBulbMats.Count)) * Mathf.PI * 2f;
                float local = 0.55f + 0.45f * Mathf.Sin(clock * (2.2f + treePulse) + phase);
                float bright = (0.55f + treePulse * 1.35f) * nightBoost * twinkle * Mathf.Lerp(0.7f, 1.25f, local * wave);
                Color baseCol = mat.color;
                // Keep hue, scale intensity via alpha-ish / HDR-ish boost on rgb
                Color c = new Color(
                    Mathf.Clamp(baseCol.r * bright / Mathf.Max(0.01f, baseCol.maxColorComponent) * (0.9f + treePulse), 0f, 8f),
                    Mathf.Clamp(baseCol.g * bright / Mathf.Max(0.01f, baseCol.maxColorComponent) * (0.7f + treePulse * 0.5f), 0f, 6f),
                    Mathf.Clamp(baseCol.b * bright / Mathf.Max(0.01f, baseCol.maxColorComponent) * (0.5f + treePulse * 0.35f), 0f, 5f),
                    1f);
                // Preserve original palette hue better:
                Color pal = PaletteFor(i);
                c = pal * (0.65f + treePulse * 1.55f) * nightBoost * twinkle * (0.75f + 0.35f * local);
                if (mat.HasProperty("_Color")) mat.color = c;
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            }

            if (treeNeonFill != null)
                treeNeonFill.intensity = (3.6f + treePulse * 8.5f) * nightBoost + nightRead * 2f;
            if (treeStarLight != null)
                treeStarLight.intensity = (2.0f + treePulse * 4.5f) * twinkle;
            if (treeStarMat != null)
            {
                float s = 1.0f + treePulse * 1.6f;
                Color gold = new Color(1.0f * s, 0.72f * s, 0.18f * s, 1f);
                if (treeStarMat.HasProperty("_Color")) treeStarMat.color = gold;
                if (treeStarMat.HasProperty("_EmissionColor"))
                    treeStarMat.SetColor("_EmissionColor", new Color(2.4f * s, 1.35f * s, 0.28f * s));
            }
        }

        private static Color PaletteFor(int i)
        {
            Color[] palette =
            {
                new Color(2.4f, 0.55f, 0.22f),
                new Color(0.35f, 2.1f, 0.55f),
                new Color(0.35f, 0.75f, 2.4f),
                new Color(2.3f, 1.55f, 0.25f),
                new Color(2.2f, 0.35f, 1.1f),
            };
            return palette[i % palette.Length];
        }

        private void StepGifts(float dt)
        {
            for (int i = 0; i < gifts.Count; i++)
            {
                var t = gifts[i];
                if (t == null) continue;
                giftPhase[i] += dt * (1.6f + (i % 3) * 0.35f + treePulse * 0.8f);
                float bounce = Mathf.Abs(Mathf.Sin(giftPhase[i])) * (0.04f + treePulse * 0.06f);
                var p = t.position;
                t.position = new Vector3(p.x, giftBaseY[i] + bounce, p.z);
                t.rotation = Quaternion.Euler(0f, t.eulerAngles.y + dt * (8f + i), Mathf.Sin(giftPhase[i]) * 3f);
            }
        }

        private void StepCabin(float dt)
        {
            float flicker = 1f + 0.08f * Mathf.Sin(clock * 9.3f) + 0.05f * Mathf.Sin(clock * 17.1f);
            float night = Mathf.Lerp(0.7f, 1.35f, nightRead);
            if (fireplaceLight != null)
                fireplaceLight.intensity = (2.8f + streak * 0.15f) * flicker * night;
            if (windowWarmLight != null)
                windowWarmLight.intensity = Mathf.Lerp(4.5f, 12f, nightRead) * (0.9f + 0.1f * flicker);
            if (fireplaceGlowMat != null && fireplaceGlowMat.HasProperty("_Color"))
            {
                float g = (1.4f + 0.35f * flicker) * night;
                fireplaceGlowMat.color = new Color(2.4f * g / 1.6f, 0.55f * g / 1.6f, 0.12f, 0.9f);
            }
            if (windowGlassMat != null && windowGlassMat.HasProperty("_Color"))
            {
                float g = (1.2f + 0.25f * flicker) * night;
                windowGlassMat.color = new Color(2.13f * g / 1.5f, 0.76f * g / 1.5f, 0.13f, 1f);
            }
        }

        private void StepSnow(float dt)
        {
            if (softSnow == null) return;
            // Soft snow rate rises a bit with night (compose GRK-03) but stays exclusive soft layer
            float rate = 35f + nightRead * 55f + treePulse * 20f;
            var emission = softSnow.emission;
            emission.rateOverTime = rate;
            if (!softSnow.isPlaying) softSnow.Play(true);
        }

        private void TrySubscribe()
        {
            if (liveDriver == null) return;
            if (liveDriver.Session == null) return;
            if (noticeSubscribed && subscribedSession == liveDriver.Session) return;
            Unsubscribe();
            subscribedSession = liveDriver.Session;
            subscribedSession.NoticePublished += HandleNotice;
            noticeSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (noticeSubscribed && subscribedSession != null)
                subscribedSession.NoticePublished -= HandleNotice;
            noticeSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (lastVenue != VenuePresetKind.ChristmasEve && !forceActive) return;

            if (notice.kind == RackRushEvent.ShotResolved)
            {
                if (missionClock < 0f) missionClock = 0f;
                if (notice.made)
                {
                    westieEnergy = Mathf.Clamp01(westieEnergy + 0.35f);
                    if (westieRoot != null && westieRoot.activeSelf &&
                        (westieAction == WestieAction.Idle || westieAction == WestieAction.Sniff || westieAction == WestieAction.Walk))
                    {
                        PoseWestieCheer();
                    }
                }
                else
                {
                    // miss softens pulse slightly toward base
                    treePulse = Mathf.Max(0.28f, treePulse * 0.72f);
                }
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                streak = 0;
                treePulse = 0.32f;
                westieEnergy = 0f;
            }
            else if (notice.kind == RackRushEvent.BallReleased)
            {
                if (missionClock < 0f) missionClock = 0f;
            }
        }

        private static void GateParticles(ParticleSystem ps, bool on)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.enabled = on;
            if (!on) ps.Pause(true);
            else if (!ps.isPlaying) ps.Play(true);
        }

        private Transform MakeMeshPart(Transform parent, string name, Mesh mesh,
            Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = localRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        private Transform MakePart(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyCollider(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>
        /// GRK-20 · Procedural jagged conical pine crown.
        /// Builds outward-pointing sprig quads on stacked rings so the silhouette reads as
        /// layered pine needles rather than stacked cylinders. When <paramref name="snowCap"/>
        /// is true, only the outer tip of each sprig is kept (snow-edge rims).
        /// </summary>
        private Mesh BuildJaggedPineCrownMesh(
            int layers, float height, float baseRadius, float tipRadius,
            float crownBaseY, bool snowCap, int seed)
        {
            var rng = new System.Random(seed ^ (snowCap ? 9173 : 4417));
            var verts = new List<Vector3>(layers * 160);
            var norms = new List<Vector3>(layers * 160);
            var uvs = new List<Vector2>(layers * 160);
            var tris = new List<int>(layers * 240);

            void AddSprig(Vector3 root, Vector3 tip, Vector3 side, float halfW, float roll)
            {
                Vector3 foot = side * (halfW * 0.72f);
                Vector3 crown = side * halfW;
                foot.y += halfW * roll * 0.35f;
                crown.y += halfW * roll;
                Vector3 baseL = root - foot;
                Vector3 baseR = root + foot;
                Vector3 mid = Vector3.Lerp(root, tip, 0.55f);
                mid.y += (snowCap ? 0.012f : 0.004f) + halfW * 0.22f;
                Vector3 midL = mid - crown;
                Vector3 midR = mid + crown;
                Vector3 tipL = tip - foot * 0.40f;
                Vector3 tipR = tip + foot * 0.40f;

                if (snowCap)
                {
                    // Keep only the outer tip fringe as snow edge
                    tipL.y += 0.014f;
                    tipR.y += 0.014f;
                    midL.y += 0.010f;
                    midR.y += 0.010f;
                    baseL = Vector3.Lerp(midL, tipL, 0.35f);
                    baseR = Vector3.Lerp(midR, tipR, 0.35f);
                    midL = Vector3.Lerp(midL, tipL, 0.15f);
                    midR = Vector3.Lerp(midR, tipR, 0.15f);
                }

                int i0 = verts.Count;
                Vector3[] corners = { baseL, baseR, midL, midR, tipL, tipR };
                Vector2[] coords =
                {
                    new Vector2(0f, 0f), new Vector2(0f, 1f),
                    new Vector2(0.55f, 0f), new Vector2(0.55f, 1f),
                    new Vector2(1f, 0f), new Vector2(1f, 1f)
                };
                Vector3 faceN = Vector3.Cross(midR - baseL, tip - baseL).normalized;
                if (faceN.sqrMagnitude < 1e-6f) faceN = Vector3.up;
                for (int c = 0; c < 6; c++)
                {
                    verts.Add(corners[c]);
                    norms.Add(faceN);
                    uvs.Add(coords[c]);
                }
                int[] idx = { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4 };
                for (int k = 0; k < idx.Length; k++) tris.Add(i0 + idx[k]);
            }

            float crownTopY = height - 0.08f;
            for (int layer = 0; layer < layers; layer++)
            {
                float up = layer / (float)(layers - 1);
                float y = Mathf.Lerp(crownBaseY, crownTopY, up);
                // Conical taper with mild bulge mid-tree
                float taper = Mathf.Pow(1f - up, 0.72f);
                float bulge = 1f + 0.08f * Mathf.Sin(up * Mathf.PI);
                float radius = Mathf.Lerp(tipRadius, baseRadius, taper) * bulge;

                // Dense umbrella skirt: many arms, each a downward-angled sprig
                int arms = up < 0.35f ? 14 : (up < 0.70f ? 12 : 9);
                float layerDrop = Mathf.Lerp(0.55f, 0.22f, up); // lower skirts droop more
                for (int arm = 0; arm < arms; arm++)
                {
                    float a = layer * 2.513f + arm * (Mathf.PI * 2f / arms)
                              + ((float)rng.NextDouble() - 0.5f) * 0.28f;
                    float jagged = 0.82f + (float)rng.NextDouble() * 0.28f;
                    float outLen = radius * jagged;
                    float width = outLen * (0.22f + (float)rng.NextDouble() * 0.10f);
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));

                    // Root sits on an inner ring so skirts overlap into a filled cone
                    float inner = radius * 0.18f;
                    Vector3 rootPos = new Vector3(outward.x * inner, y, outward.z * inner);
                    Vector3 end = rootPos + outward * (outLen - inner);
                    end.y -= layerDrop * (0.55f + (float)rng.NextDouble() * 0.25f);
                    float roll = ((float)rng.NextDouble() - 0.5f) * 0.7f;
                    AddSprig(rootPos, end, side, width, roll);

                    // Two side forks for jagged silhouette (skip snow-only density blowup a bit)
                    if (!snowCap || arm % 2 == 0)
                    {
                        for (int j = -1; j <= 1; j += 2)
                        {
                            float off = 0.28f + (float)rng.NextDouble() * 0.30f;
                            Vector3 fork = Vector3.Lerp(rootPos, end, off);
                            Vector3 edge = end
                                           + outward * (width * 0.08f)
                                           + side * (j * width * (0.55f + 0.35f * (float)rng.NextDouble()));
                            edge.y -= width * (0.15f + (float)rng.NextDouble() * 0.20f);
                            AddSprig(fork, edge, side, width * 0.55f, j * (0.35f + (float)rng.NextDouble() * 0.45f));
                        }
                    }
                }

                // Secondary filled ring slightly above (fills gaps between main skirts)
                if (!snowCap)
                {
                    int fillArms = arms / 2;
                    for (int arm = 0; arm < fillArms; arm++)
                    {
                        float a = layer * 1.7f + arm * (Mathf.PI * 2f / fillArms) + 0.37f;
                        Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                        float inner = radius * 0.10f;
                        float outLen = radius * (0.70f + (float)rng.NextDouble() * 0.18f);
                        Vector3 rootPos = new Vector3(outward.x * inner, y + 0.08f, outward.z * inner);
                        Vector3 end = rootPos + outward * (outLen - inner);
                        end.y -= layerDrop * 0.35f;
                        AddSprig(rootPos, end, side, outLen * 0.16f, ((float)rng.NextDouble() - 0.5f) * 0.5f);
                    }
                }
            }

            // Tip tuft
            for (int layer = 0; layer < 4; layer++)
            {
                float y = crownTopY - 0.42f + layer * 0.10f;
                for (int arm = 0; arm < 6; arm++)
                {
                    float a = layer * 2.4f + arm * 1.9f + (float)rng.NextDouble() * 0.3f;
                    float r = 0.16f * (1f - layer * 0.18f) * (0.75f + (float)rng.NextDouble() * 0.4f);
                    Vector3 start = new Vector3(0f, y, 0f);
                    Vector3 end = new Vector3(Mathf.Cos(a) * r, y + 0.04f, Mathf.Sin(a) * r);
                    Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    AddSprig(start, end, side, r * 0.50f, ((float)rng.NextDouble() - 0.4f) * 0.8f);
                }
            }

            var mesh = new Mesh { name = snowCap ? "GRK20_PineSnowEdges" : "GRK20_PineNeedles" };
            if (verts.Count > 65000)
            {
                // Safety: Unity default 16-bit index; densify carefully
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            runtimeMeshes.Add(mesh);
            return mesh;
        }

        /// <summary>GRK-20 · Extruded 5-point gold star (replaces sphere proxy).</summary>
        private Mesh BuildGoldStarMesh(float outerR, float innerR, float depth)
        {
            var verts = new List<Vector3>(40);
            var tris = new List<int>(120);
            // Front + back star rings (10 points each: alternating outer/inner)
            for (int face = 0; face < 2; face++)
            {
                float z = face == 0 ? depth * 0.5f : -depth * 0.5f;
                int baseIdx = verts.Count;
                verts.Add(new Vector3(0f, 0f, z)); // center
                for (int i = 0; i < 10; i++)
                {
                    float ang = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / 10f);
                    float r = (i % 2 == 0) ? outerR : innerR;
                    verts.Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, z));
                }
                for (int i = 0; i < 10; i++)
                {
                    int a = baseIdx;
                    int b = baseIdx + 1 + i;
                    int c = baseIdx + 1 + ((i + 1) % 10);
                    if (face == 0)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                    }
                }
            }
            // Side walls between front/back perimeter
            int frontFirst = 1;
            int backFirst = 12; // 0 center + 10 ring = 11, then back center at 11, ring starts 12
            for (int i = 0; i < 10; i++)
            {
                int f0 = frontFirst + i;
                int f1 = frontFirst + ((i + 1) % 10);
                int b0 = backFirst + i;
                int b1 = backFirst + ((i + 1) % 10);
                tris.Add(f0); tris.Add(b0); tris.Add(f1);
                tris.Add(f1); tris.Add(b0); tris.Add(b1);
            }

            var mesh = new Mesh { name = "GRK20_GoldStar" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            runtimeMeshes.Add(mesh);
            return mesh;
        }

        private Material NewStdMat(Color tint, float metal, float rough)
        {
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = tint
            };
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 1f - rough);
            runtimeMats.Add(mat);
            return mat;
        }

        private Material NewGlowMat(Color tint)
        {
            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("AiBA/AdditiveGlow")
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Unlit/Color");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_Color")) mat.color = tint;
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            runtimeMats.Add(mat);
            return mat;
        }

        /// <summary>GRK-20 exclusive Cull-Off lit spruce/snow for thin needle quads.</summary>
        private Material NewPineMat(Color tint, float gloss)
        {
            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAChristmasPineNeedle")
                        ?? Shader.Find("AiBA/ChristmasPineNeedle")
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Diffuse");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, color = tint };
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            runtimeMats.Add(mat);
            return mat;
        }

        private Material NewParticleMat(Color tint)
        {
            Shader sh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            ParticleSoftTextureUtil.BindSoftAdditive(mat);
            // PIT-01 aware callers use Color32 on ParticleSystem.startColor; material tint is Color
            if (mat.HasProperty("_Color")) mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            runtimeMats.Add(mat);
            return mat;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
        }

        private void TeardownVisuals()
        {
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
                root = null;
            }
            softSnow = null;
            fireSparks = null;
            chimneySmoke = null;
            treeRoot = null;
            treeNeonFill = null;
            treeStarLight = null;
            treeStarMat = null;
            treeNeedlesMat = treeTrunkMat = treeSnowMat = treeWireMat = null;
            pineNeedleLayerCount = 0;
            hasPineCrownMesh = false;
            hasGoldStarMesh = false;
            westieRoot = null;
            westieBody = westieHead = westieTail = null;
            westieEarL = westieEarR = westieForeL = westieForeR = westieHindL = westieHindR = westieScarf = null;
            westieCoatMat = westieNoseMat = null;
            cabinRoot = null;
            fireplaceLight = windowWarmLight = null;
            fireplaceGlowMat = windowGlassMat = null;
            treeBulbs.Clear();
            treeBulbMats.Clear();
            gifts.Clear();
            giftPhase.Clear();
            giftBaseY.Clear();
            giftMats.Clear();
            foreach (var m in runtimeMats)
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            runtimeMats.Clear();
            foreach (var mesh in runtimeMeshes)
                if (mesh != null)
                {
                    if (Application.isPlaying) Object.Destroy(mesh);
                    else Object.DestroyImmediate(mesh);
                }
            runtimeMeshes.Clear();
            built = false;
        }
    }
}
