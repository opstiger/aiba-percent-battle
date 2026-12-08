using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-19 · Exclusive indoor / theater90s 3D court-prop detail (Web props.js + model-detail.js shot clock
    /// + arena.js scoreboard cues). GRK-30 rounds housing/frame silhouettes (procedural). Adds dual-panel 24s lightbox (amber → red when low), a courtside
    /// tech/scorer table, and a glowing scoreboard. Coexists with AGY <see cref="IndoorArenaAtmosphere"/>
    /// backboard ShotClock (PIT-04: no second 2D HUD, no dirty shared edits).
    /// Timer source: <c>Session.Current.remainingTicks</c> (60 TPS). Rack-rush has no real NBA possession
    /// 24s clock — the 24 face clamps level remaining seconds into 0..24 (same heuristic family as AGY).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CourtPropsDetailEnhancer : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16";
        public const int ShotClockMax = 24;
        public const int LowClockThreshold = 5;
        public const int TicksPerSecond = 60;

        private GameObject propsRoot;
        private GameObject clockRoot;
        private GameObject techTableRoot;
        private GameObject scoreboardRoot;
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>(8);
        private readonly List<Material> ownedMaterials = new List<Material>(24);
        private readonly List<Mesh> ownedMeshes = new List<Mesh>(4);

        private Texture2D dualClockTex;
        private Texture2D scoreboardTex;
        private Material dualClockMat;
        private Material scoreboardMat;
        private Material housingMat;
        private Material accentMat;
        private Material tableMat;
        private Material monitorMat;
        private Material glowEdgeMat;

        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private RackRushSession subscribedSession;
        private bool snapshotSubscribed;
        private bool built;
        private bool hasGrk30PropsSilhouette;
        private Mesh roundedBoxMesh;
        private bool venueEligible;
        private bool verifyForced;
        private bool lastPaused;
        private bool hasForcedClock;
        private bool hasForcedScores;

        private int lastGameSeconds = -1;
        private int lastShotClockSeconds = -1;
        private int lastYouScore = -1;
        private int lastOppScore = -1;
        private int lastScoreboardGameSeconds = -1;
        private int forcedGameSeconds;
        private int forcedShotClockSeconds;
        private int forcedYouScore;
        private int forcedOppScore;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);

        public bool IsBuilt => built;
        public bool IsVenueEligible => venueEligible;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsSnapshotSubscribed => snapshotSubscribed;
        public int LastGameSeconds => lastGameSeconds;
        public int LastShotClockSeconds => lastShotClockSeconds;
        public bool IsClockRed => lastShotClockSeconds >= 0 && lastShotClockSeconds <= LowClockThreshold;
        public int LastYouScore => lastYouScore;
        public int LastOppScore => lastOppScore;
        public bool HasClockRoot => clockRoot != null && clockRoot.activeInHierarchy;
        public bool HasTechTable => techTableRoot != null && techTableRoot.activeInHierarchy;
        public bool HasScoreboard => scoreboardRoot != null && scoreboardRoot.activeInHierarchy;
        public bool HasGrk30PropsSilhouette => hasGrk30PropsSilhouette && HasClockRoot && HasTechTable && HasScoreboard;
        public const string TimerSourceNote =
            "Session.Current.remainingTicks @ 60 TPS → game MM:SS; 24s face = clamp(seconds,0,24). " +
            "Rack-rush / Speed100 / Percent Battle have no NBA possession shot-clock — heuristic only (matches IndoorArenaAtmosphere family).";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            try
            {
                if (FindFirstObjectByType<CourtPropsDetailEnhancer>() != null) return;
                var host = new GameObject("CourtPropsDetailEnhancer");
                DontDestroyOnLoad(host);
                host.AddComponent<CourtPropsDetailEnhancer>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK-19] AutoMount skipped: " + ex.Message);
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
            if (!hasForcedClock || !hasForcedScores)
                PullLiveStateAndRedraw(force: false);
        }

        public void ForceActivateForVerify(VenuePresetKind kind)
        {
            verifyForced = true;
            venueEligible = IsTargetVenue(kind);
            lastVenue = kind;
            SetPaused(false);
            hasForcedClock = false;
            hasForcedScores = false;
            if (venueEligible)
            {
                EnsureBuilt(kind);
                if (propsRoot != null) propsRoot.SetActive(true);
            }
            else
            {
                GrkVenueFxLifecycle.HideRoot(propsRoot);
            }
        }

        public void SetClockSecondsForVerify(int gameSeconds, int shotClockSeconds)
        {
            hasForcedClock = true;
            forcedGameSeconds = Mathf.Max(0, gameSeconds);
            forcedShotClockSeconds = Mathf.Clamp(shotClockSeconds, 0, ShotClockMax);
            ApplyClock(forcedGameSeconds, forcedShotClockSeconds, force: true);
        }

        public void SetScoresForVerify(int you, int opp)
        {
            hasForcedScores = true;
            forcedYouScore = Mathf.Max(0, you);
            forcedOppScore = Mathf.Max(0, opp);
            ApplyScoreboard(forcedYouScore, forcedOppScore, lastGameSeconds >= 0 ? lastGameSeconds : forcedGameSeconds, force: true);
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
        }

        public void ResetOnSwitch()
        {
            lastGameSeconds = -1;
            lastShotClockSeconds = -1;
            lastYouScore = -1;
            lastOppScore = -1;
            lastScoreboardGameSeconds = -1;
            hasForcedClock = false;
            hasForcedScores = false;
            if (built && venueEligible)
            {
                ApplyClock(24, 24, force: true);
                ApplyScoreboard(0, 0, 24, force: true);
            }
        }

        /// <summary>GRK-22 verifier: hide props for non-target venue.</summary>
        public void ForceDeactivateForVerify()
        {
            venueEligible = false;
            verifyForced = true;
            GrkVenueFxLifecycle.HideRoot(propsRoot);
        }

        public GameObject FxRoot => propsRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(propsRoot);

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
                // GRK-22: deactivate props root + clear residual lights/particles
                GrkVenueFxLifecycle.HideRoot(propsRoot);
                return;
            }

            EnsureBuilt(active);
            if (propsRoot != null) propsRoot.SetActive(true);
            PullLiveStateAndRedraw(force: true);
        }

        private static bool IsTargetVenue(VenuePresetKind kind) =>
            kind == VenuePresetKind.Indoor || kind == VenuePresetKind.Theater90s;

        private void EnsureBuilt(VenuePresetKind kind)
        {
            if (built && propsRoot != null) return;

            TearDownOwned();
            bool theater = kind == VenuePresetKind.Theater90s;

            propsRoot = new GameObject("GRK19_CourtPropsDetail");
            propsRoot.transform.SetParent(transform, false);

            housingMat = MakeLit(new Color(0.12f, 0.13f, 0.16f), 0.55f, 0.42f); // GRK-30: more metal/gloss on housing
            accentMat = MakeLit(theater ? new Color(0.55f, 0.12f, 0.14f) : new Color(0.10f, 0.18f, 0.42f), 0.35f, 0.55f);
            tableMat = MakeLit(new Color(0.18f, 0.16f, 0.14f), 0.15f, 0.28f);
            monitorMat = MakeEmissive(new Color(0.05f, 0.07f, 0.10f), new Color(0.15f, 0.55f, 0.85f) * 0.55f);
            glowEdgeMat = MakeEmissive(new Color(0.05f, 0.06f, 0.08f),
                (theater ? new Color(1f, 0.55f, 0.18f) : new Color(0.35f, 0.85f, 1f)) * 1.1f);

            dualClockTex = new Texture2D(256, 256, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "GRK19_DualShotClock"
            };
            ownedTextures.Add(dualClockTex);
            dualClockMat = MakeScreenEmissive(dualClockTex, "GRK19_DualClockScreen");

            scoreboardTex = new Texture2D(512, 256, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "GRK19_Scoreboard"
            };
            ownedTextures.Add(scoreboardTex);
            scoreboardMat = MakeScreenEmissive(scoreboardTex, "GRK19_ScoreboardScreen");
            BindMap(scoreboardMat, scoreboardTex, flipU: true);

            BuildShotClockLightboxes(theater);
            BuildTechScorerTable(theater);
            BuildGlowingScoreboard(theater);
            hasGrk30PropsSilhouette = HasClockRoot && HasTechTable && HasScoreboard;

            built = true;
            ApplyClock(24, 24, force: true);
            ApplyScoreboard(0, 0, 24, force: true);
            Debug.Log($"[GRK-19] built props for {kind} · {TimerSourceNote}");
        }

        private void BuildShotClockLightboxes(bool theater)
        {
            clockRoot = new GameObject("GRK19_ShotClockLightboxes");
            clockRoot.transform.SetParent(propsRoot.transform, false);

            // Sideline dual towers — leave AGY backboard ShotClockHousing alone (PIT-04).
            float z = -7.15f;
            float y = 3.35f;
            float xSpan = 7.55f;
            BuildOneClockTower(clockRoot.transform, "ClockTower_L", new Vector3(-xSpan, y, z), faceInward: true, theater);
            BuildOneClockTower(clockRoot.transform, "ClockTower_R", new Vector3(xSpan, y, z), faceInward: false, theater);
        }

        private void BuildOneClockTower(Transform parent, string name, Vector3 pos, bool faceInward, bool theater)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            // Face toward court center (+X for left tower, -X for right).
            float yaw = faceInward ? 90f : -90f;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // Slightly taller post on theater for balcony sightlines.
            float postH = theater ? 3.35f : 3.1f;
            CreateBox(root.transform, "Post", new Vector3(0f, -postH * 0.5f, 0f), new Vector3(0.14f, postH, 0.14f), housingMat);
            // Housing sits BEHIND the LED face so the dual-clock texture stays visible (no solid bezel slab).
            CreateBox(root.transform, "Housing", new Vector3(0f, 0f, -0.06f), new Vector3(0.78f, 0.92f, 0.22f), housingMat);
            CreateBox(root.transform, "Hood", new Vector3(0f, 0.50f, 0.02f), new Vector3(0.84f, 0.08f, 0.34f), accentMat);
            // Open frame rails around the screen (not a solid occluding plate).
            CreateBox(root.transform, "FrameL", new Vector3(-0.34f, 0f, 0.12f), new Vector3(0.05f, 0.78f, 0.04f), accentMat);
            CreateBox(root.transform, "FrameR", new Vector3(0.34f, 0f, 0.12f), new Vector3(0.05f, 0.78f, 0.04f), accentMat);
            CreateBox(root.transform, "FrameT", new Vector3(0f, 0.38f, 0.12f), new Vector3(0.73f, 0.05f, 0.04f), accentMat);
            CreateBox(root.transform, "FrameB", new Vector3(0f, -0.38f, 0.12f), new Vector3(0.73f, 0.05f, 0.04f), accentMat);

            // Thin display slab (AGY ShotClockDisplay style) — more reliable than Transparent Quad in batch Render.
            CreateBox(root.transform, "DualClockScreen", new Vector3(0f, 0f, 0.145f), new Vector3(0.62f, 0.70f, 0.02f), dualClockMat);

            // Soft glow strip that intensifies when clock is red (driven via emission later).
            CreateBox(root.transform, "LowWarnStrip", new Vector3(0f, -0.42f, 0.16f), new Vector3(0.62f, 0.04f, 0.02f), glowEdgeMat);
        }

        private void BuildTechScorerTable(bool theater)
        {
            techTableRoot = new GameObject("GRK19_TechScorerTable");
            techTableRoot.transform.SetParent(propsRoot.transform, false);
            // Right sideline courtside — clear of playable floor.
            techTableRoot.transform.position = new Vector3(8.35f, 0f, -1.8f);

            CreateBox(techTableRoot.transform, "TableTop", new Vector3(0f, 0.78f, 0f), new Vector3(2.6f, 0.06f, 0.72f), tableMat);
            CreateBox(techTableRoot.transform, "Skirt", new Vector3(0f, 0.40f, 0f), new Vector3(2.45f, 0.70f, 0.55f), housingMat);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.05f + i * 0.70f;
                CreateBox(techTableRoot.transform, $"Leg_{i}", new Vector3(x, 0.36f, 0.28f), new Vector3(0.07f, 0.72f, 0.07f), housingMat);
                CreateBox(techTableRoot.transform, $"LegB_{i}", new Vector3(x, 0.36f, -0.28f), new Vector3(0.07f, 0.72f, 0.07f), housingMat);
            }

            // Monitors / laptop proxies + LED status strip (tech table, not HUD).
            for (int i = 0; i < 3; i++)
            {
                float x = -0.85f + i * 0.85f;
                CreateBox(techTableRoot.transform, $"MonitorBase_{i}", new Vector3(x, 0.86f, -0.05f), new Vector3(0.42f, 0.04f, 0.28f), housingMat);
                var mon = CreateBox(techTableRoot.transform, $"Monitor_{i}", new Vector3(x, 1.12f, -0.12f), new Vector3(0.48f, 0.32f, 0.04f), monitorMat);
                mon.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }

            CreateBox(techTableRoot.transform, "ScorerBadge", new Vector3(0f, 0.82f, 0.30f), new Vector3(1.1f, 0.08f, 0.08f), accentMat);
            CreateBox(techTableRoot.transform, "CableTray", new Vector3(0f, 0.55f, 0.34f), new Vector3(2.2f, 0.08f, 0.10f), housingMat);

            // Two seated tech silhouette proxies (boxes — not Web GLB humans).
            for (int i = 0; i < 2; i++)
            {
                float x = -0.55f + i * 1.1f;
                var seat = new GameObject($"TechSeat_{i}");
                seat.transform.SetParent(techTableRoot.transform, false);
                seat.transform.localPosition = new Vector3(x, 0f, 0.55f);
                CreateBox(seat.transform, "Torso", new Vector3(0f, 0.95f, 0f), new Vector3(0.34f, 0.55f, 0.28f),
                    MakeLit(theater ? new Color(0.35f, 0.10f, 0.12f) : new Color(0.12f, 0.14f, 0.22f), 0.05f, 0.2f));
                CreateBox(seat.transform, "Head", new Vector3(0f, 1.38f, 0.02f), new Vector3(0.18f, 0.22f, 0.18f),
                    MakeLit(new Color(0.45f, 0.34f, 0.28f), 0.02f, 0.25f));
            }
        }

        private void BuildGlowingScoreboard(bool theater)
        {
            scoreboardRoot = new GameObject("GRK19_GlowingScoreboard");
            scoreboardRoot.transform.SetParent(propsRoot.transform, false);
            // Hung over midcourt-ish so it reads from arc-top / broadcast without fighting AGY banners.
            scoreboardRoot.transform.position = new Vector3(0f, theater ? 9.6f : 10.4f, -2.2f);

            // Core chassis behind the LED faces — open trim rails only (no solid occluding plate).
            CreateBox(scoreboardRoot.transform, "Frame", Vector3.zero, new Vector3(4.4f, 2.2f, 0.45f), housingMat);
            CreateBox(scoreboardRoot.transform, "TrimL", new Vector3(-2.05f, 0f, 0.24f), new Vector3(0.08f, 1.95f, 0.06f), accentMat);
            CreateBox(scoreboardRoot.transform, "TrimR", new Vector3(2.05f, 0f, 0.24f), new Vector3(0.08f, 1.95f, 0.06f), accentMat);
            CreateBox(scoreboardRoot.transform, "TrimT", new Vector3(0f, 0.98f, 0.24f), new Vector3(4.18f, 0.08f, 0.06f), accentMat);
            CreateBox(scoreboardRoot.transform, "TrimB", new Vector3(0f, -0.98f, 0.24f), new Vector3(4.18f, 0.08f, 0.06f), accentMat);
            CreateBox(scoreboardRoot.transform, "TopBar", new Vector3(0f, 1.12f, 0f), new Vector3(4.5f, 0.12f, 0.6f), glowEdgeMat);

            CreateBox(scoreboardRoot.transform, "ScoreFace_Front", new Vector3(0f, 0f, 0.28f), new Vector3(3.9f, 1.75f, 0.03f), scoreboardMat);
            CreateBox(scoreboardRoot.transform, "ScoreFace_Back", new Vector3(0f, 0f, -0.28f), new Vector3(3.9f, 1.75f, 0.03f), scoreboardMat);

            // Suspension cables (proxy cylinders via thin boxes).
            for (int i = 0; i < 4; i++)
            {
                float x = -1.6f + (i % 2) * 3.2f;
                float z = i < 2 ? 0.18f : -0.18f;
                CreateBox(scoreboardRoot.transform, $"Cable_{i}", new Vector3(x, 2.4f, z), new Vector3(0.04f, 3.2f, 0.04f), housingMat);
            }
        }

        private void PullLiveStateAndRedraw(bool force)
        {
            int gameSec;
            int you;
            int opp;

            if (hasForcedClock)
            {
                gameSec = forcedGameSeconds;
            }
            else if (liveDriver != null && liveDriver.Session != null && !liveDriver.IsInMenu)
            {
                gameSec = Mathf.Max(0, Mathf.CeilToInt(liveDriver.Session.Current.remainingTicks / (float)TicksPerSecond));
            }
            else
            {
                gameSec = 24;
            }

            int shotSec = hasForcedClock
                ? forcedShotClockSeconds
                : Mathf.Clamp(gameSec, 0, ShotClockMax);

            if (hasForcedScores)
            {
                you = forcedYouScore;
                opp = forcedOppScore;
            }
            else if (liveDriver != null && liveDriver.Session != null && !liveDriver.IsInMenu)
            {
                you = liveDriver.Session.Current.totalScore;
                opp = liveDriver.Session.OpponentScore;
            }
            else
            {
                you = 0;
                opp = 0;
            }

            ApplyClock(gameSec, shotSec, force);
            ApplyScoreboard(you, opp, gameSec, force);
        }

        private void ApplyClock(int gameSeconds, int shotClockSeconds, bool force)
        {
            if (!built || dualClockTex == null) return;
            shotClockSeconds = Mathf.Clamp(shotClockSeconds, 0, ShotClockMax);
            gameSeconds = Mathf.Max(0, gameSeconds);
            if (!force && gameSeconds == lastGameSeconds && shotClockSeconds == lastShotClockSeconds)
                return;

            lastGameSeconds = gameSeconds;
            lastShotClockSeconds = shotClockSeconds;
            RedrawDualClock(dualClockTex, gameSeconds, shotClockSeconds);
            if (glowEdgeMat != null && glowEdgeMat.HasProperty("_EmissionColor"))
            {
                Color warn = IsClockRed
                    ? new Color(1f, 0.18f, 0.12f) * 2.2f
                    : new Color(0.35f, 0.85f, 1f) * 0.55f;
                glowEdgeMat.SetColor("_EmissionColor", warn);
            }
        }

        private void ApplyScoreboard(int you, int opp, int gameSeconds, bool force)
        {
            if (!built || scoreboardTex == null) return;
            if (!force && you == lastYouScore && opp == lastOppScore && gameSeconds == lastScoreboardGameSeconds)
                return;
            lastYouScore = you;
            lastOppScore = opp;
            lastScoreboardGameSeconds = gameSeconds;
            RedrawScoreboard(scoreboardTex, you, opp, gameSeconds);
        }

        private void SyncPause()
        {
            bool paused = liveDriver != null && (liveDriver.IsGameplayPaused || liveDriver.IsInMenu);
            lastPaused = paused;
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
            if (subscribedSession == liveDriver.Session && snapshotSubscribed) return;
            Unsubscribe();
            subscribedSession = liveDriver.Session;
            subscribedSession.SnapshotPublished += HandleSnapshot;
            snapshotSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null && snapshotSubscribed)
                subscribedSession.SnapshotPublished -= HandleSnapshot;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void HandleSnapshot(RackRushSnapshot snap)
        {
            if (verifyForced || hasForcedClock) return;
            if (!venueEligible || !built || lastPaused) return;
            int gameSec = Mathf.Max(0, Mathf.CeilToInt(snap.remainingTicks / (float)TicksPerSecond));
            int shotSec = Mathf.Clamp(gameSec, 0, ShotClockMax);
            int you = snap.totalScore;
            int opp = liveDriver != null && liveDriver.Session != null ? liveDriver.Session.OpponentScore : 0;
            ApplyClock(gameSec, shotSec, force: false);
            if (!hasForcedScores)
                ApplyScoreboard(you, opp, gameSec, force: false);
        }

        private void RedrawDualClock(Texture2D tex, int gameSeconds, int shotClockSeconds)
        {
            int w = tex.width;
            int h = tex.height;
            var pixels = new Color32[w * h];
            var bg = new Color32(6, 8, 13, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            tex.SetPixels32(pixels);

            // Outer frame
            FillRect(tex, 4, 4, w - 8, h - 8, new Color32(40, 50, 66, 255));
            FillRect(tex, 10, 10, w - 20, h - 20, bg);

            // Top game-clock panel
            FillRect(tex, 18, h - 78, w - 36, 58, new Color32(12, 16, 24, 255));
            DrawRect(tex, 18, h - 78, w - 36, 58, new Color32(61, 73, 92, 255));
            int mm = gameSeconds / 60;
            int ss = gameSeconds % 60;
            string gameTxt = $"{mm:D2}:{ss:D2}";
            DrawLedText(tex, 48, h - 62, gameTxt, 3, new Color32(255, 210, 63, 255));

            // Bottom 24s panel
            bool low = shotClockSeconds <= LowClockThreshold;
            var panelBg = low ? new Color32(28, 6, 8, 255) : new Color32(13, 6, 8, 255);
            var border = low ? new Color32(255, 70, 48, 255) : new Color32(255, 51, 40, 180);
            FillRect(tex, 18, 18, w - 36, 150, panelBg);
            DrawRect(tex, 20, 20, w - 40, 146, border);

            // Scanlines (Color32 bytes — PIT-01)
            var scan = new Color32(255, 60, 40, 16);
            for (int y = 24; y < 160; y += 6)
                FillRect(tex, 24, y, w - 48, 2, scan);

            var digit = low
                ? new Color32(255, 56, 46, 255)
                : new Color32(255, 170, 90, 255); // amber when healthy; red when low
            DrawLedText(tex, 55, 48, $"{shotClockSeconds:D2}", 10, digit);

            tex.Apply(false);
            RebindScreenMaps();
        }

        private void RedrawScoreboard(Texture2D tex, int you, int opp, int gameSeconds)
        {
            int w = tex.width;
            int h = tex.height;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(5, 11, t));
                byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(8, 19, t));
                byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(17, 36, t));
                var row = new Color32(r, g, b, 255);
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = row;
            }
            tex.SetPixels32(pixels);

            // Scanlines
            var scan = new Color32(126, 231, 255, 10);
            for (int y = 0; y < h; y += 6)
                FillRect(tex, 0, y, w, 2, scan);

            DrawRect(tex, 8, 8, w - 16, h - 16, new Color32(38, 56, 84, 255));
            DrawRect(tex, 18, 18, w - 36, h - 36, new Color32(255, 210, 63, 255));

            FillRect(tex, 22, h - 76, w - 44, 50, new Color32(17, 32, 61, 255));
            DrawLedText(tex, 90, h - 58, "AIBA CLUTCH", 3, new Color32(126, 231, 255, 255));

            string score = $"{Mathf.Clamp(you, 0, 999)}:{Mathf.Clamp(opp, 0, 999)}";
            DrawLedText(tex, Mathf.Max(40, (w - score.Length * 18) / 2), 110, score, 4, new Color32(255, 210, 63, 255));

            FillRect(tex, 110, 28, w - 220, 36, new Color32(8, 14, 26, 255));
            DrawRect(tex, 110, 28, w - 220, 36, new Color32(43, 66, 102, 255));
            int mm = Mathf.Max(0, gameSeconds) / 60;
            int ss = Mathf.Max(0, gameSeconds) % 60;
            string clock = $"Q  {mm:D2}:{ss:D2}";
            var clockCol = IsClockRed ? new Color32(255, 80, 60, 255) : new Color32(124, 252, 107, 255);
            DrawLedText(tex, 160, 36, clock, 3, clockCol);

            tex.Apply(false);
            RebindScreenMaps();
        }

        private static void FillRect(Texture2D tex, int x, int y, int rw, int rh, Color32 c)
        {
            for (int yy = y; yy < y + rh; yy++)
            {
                if (yy < 0 || yy >= tex.height) continue;
                for (int xx = x; xx < x + rw; xx++)
                {
                    if (xx < 0 || xx >= tex.width) continue;
                    tex.SetPixel(xx, yy, c);
                }
            }
        }

        private static void DrawRect(Texture2D tex, int x, int y, int rw, int rh, Color32 c)
        {
            FillRect(tex, x, y, rw, 2, c);
            FillRect(tex, x, y + rh - 2, rw, 2, c);
            FillRect(tex, x, y, 2, rh, c);
            FillRect(tex, x + rw - 2, y, 2, rh, c);
        }

        private static void DrawLedText(Texture2D tex, int x, int y, string text, int scale, Color32 color)
        {
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = char.ToUpperInvariant(text[i]);
                byte[] rows = LedGlyph(ch);
                for (int r = 0; r < 7; r++)
                {
                    byte bits = rows[r];
                    int py = y + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1 << (4 - c))) == 0) continue;
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++)
                            {
                                int px = cursor + c * scale + dx;
                                int qy = py + dy;
                                if (px >= 0 && px < tex.width && qy >= 0 && qy < tex.height)
                                    tex.SetPixel(px, qy, color);
                            }
                    }
                }
                cursor += 6 * scale;
            }
        }

        private static byte[] LedGlyph(char ch) => ch switch
        {
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            '2' => new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
            '3' => new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            '6' => new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            ':' => new byte[] { 0x00, 0x04, 0x00, 0x00, 0x04, 0x00, 0x00 },
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            'Q' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            'U' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ' ' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
            _ => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }
        };

        private GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            // GRK-30: rounded-box mesh for housing/frames (still a procedural proxy, not a GLB panel).
            return CreateRoundedBox(parent, name, localPos, scale, mat, bevel: 0.08f);
        }

        private GameObject CreateRoundedBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, float bevel)
        {
            if (roundedBoxMesh == null)
                roundedBoxMesh = Grk30ProceduralSilhouette.RoundedBox(1f, 1f, 1f, bevel, 2, ownedMeshes);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = roundedBoxMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private Material MakeLit(Color albedo, float metallic, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "GRK19_Lit" };
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smooth);
            ownedMaterials.Add(mat);
            return mat;
        }

        private Material MakeEmissive(Color albedo, Color emission)
        {
            var mat = MakeLit(albedo, 0.05f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            return mat;
        }

        private Material MakeScreenEmissive(Texture2D tex, string name)
        {
            // Same family as IndoorArenaAtmosphere.BuildBackboardShotClock (box + emissive map).
            var mat = MakeLit(Color.white, 0.05f, 0.2f);
            mat.name = name;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * 1.6f);
            // Default no U-flip; scoreboard path rebinds with flipU via RebindScreenMaps/ApplyScoreboard.
            BindMap(mat, tex, flipU: false);
            return mat;
        }

        private void RebindScreenMaps()
        {
            if (dualClockMat != null && dualClockTex != null) BindShotClockMap(dualClockMat, dualClockTex);
            if (scoreboardMat != null && scoreboardTex != null) BindMap(scoreboardMat, scoreboardTex, flipU: true);
        }

        /// <summary>
        /// Sideline 24s towers (GRK30 rounded box, local +Z toward center). After yaw ±90
        /// the face U axis points to the viewer's left, so "24" reads reversed — same class
        /// of bug as the Wave2 hung-scoreboard U mirror. Clamp wrap needs offset 1 or
        /// scale -1 collapses onto the U=0 column. Scoreboard keeps its existing scale-only bind.
        /// </summary>
        private static void BindShotClockMap(Material mat, Texture2D tex)
        {
            BindMap(mat, tex, flipU: true);
            var offset = new Vector2(1f, 0f);
            mat.mainTextureOffset = offset;
            if (mat.HasProperty("_BaseMap")) mat.SetTextureOffset("_BaseMap", offset);
            if (mat.HasProperty("_MainTex")) mat.SetTextureOffset("_MainTex", offset);
            if (mat.HasProperty("_EmissionMap")) mat.SetTextureOffset("_EmissionMap", offset);
        }

        private static void BindMap(Material mat, Texture2D tex, bool flipU)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            mat.mainTexture = tex;
            // Wave2: midcourt hung scoreboard faces read U-mirrored (AIBA CLUTCH / Q clock).
            var scale = flipU ? new Vector2(-1f, 1f) : Vector2.one;
            mat.mainTextureScale = scale;
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", scale);
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", scale);
            if (mat.HasProperty("_EmissionMap")) mat.SetTextureScale("_EmissionMap", scale);
        }

        private void TearDownOwned()
        {
            if (propsRoot != null)
            {
                if (Application.isPlaying) Destroy(propsRoot);
                else DestroyImmediate(propsRoot);
                propsRoot = null;
            }
            clockRoot = null;
            techTableRoot = null;
            scoreboardRoot = null;
            for (int i = 0; i < ownedMaterials.Count; i++) DestroyOwned(ownedMaterials[i]);
            for (int i = 0; i < ownedTextures.Count; i++) DestroyOwned(ownedTextures[i]);
            for (int i = 0; i < ownedMeshes.Count; i++) DestroyOwned(ownedMeshes[i]);
            ownedMaterials.Clear();
            ownedTextures.Clear();
            ownedMeshes.Clear();
            dualClockTex = null;
            scoreboardTex = null;
            dualClockMat = null;
            scoreboardMat = null;
            housingMat = accentMat = tableMat = monitorMat = glowEdgeMat = null;
            roundedBoxMesh = null;
            hasGrk30PropsSilhouette = false;
            built = false;
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
