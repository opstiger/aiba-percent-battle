using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-24 · Exclusive flagship skybox / far-horizon fog blend enhancer.
    /// Composes with VenuePresetManager / IndoorArenaAtmosphere / ProgressiveVenuesEvolution /
    /// WalkingCastleAtmosphere / GRK-05 lighting — does NOT rewrite those files (PIT-04).
    /// Soft horizontal haze band + craft-guide fog start clamp. Never a spherical vacuum-dome shell.
    /// Web baseline: 71d3509 / v2.49.16 · Aesthetics: 禁止真空罩雾.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlagshipHorizonFogEnhancer : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16";
        public const string HazeShaderName = "AiBA/FlagshipHorizonHaze";
        public const string BandRootName = "GRK24_HorizonHazeRoot";

        public enum ComposeMode : byte
        {
            /// <summary>Re-assert baseline fog when no per-frame owner is fighting us.</summary>
            AssertBaseline = 0,
            /// <summary>Only soft-clamp fog start/end toward craft range; sync band to live fogColor.</summary>
            SoftNudge = 1,
            /// <summary>Lunar vacuum — keep fog off, no haze band.</summary>
            VacuumLeave = 2
        }

        public readonly struct HorizonEntry
        {
            public readonly string VenueId;
            public readonly VenuePresetKind Kind;
            public readonly bool FogEnabled;
            public readonly FogMode FogMode;
            public readonly Color FogColor;
            public readonly float FogStart;
            public readonly float FogEnd;
            public readonly float SoftStartMax;
            public readonly float SoftStartPrefer;
            public readonly float SoftEndPrefer;
            public readonly bool BandEnabled;
            public readonly float BandRadius;
            public readonly float BandY;
            public readonly float BandHeight;
            public readonly float BandAlpha;
            public readonly Color BandTint;
            public readonly int ExtraHeightBands;
            public readonly float CamFarMin;
            public readonly ComposeMode Compose;
            public readonly string Notes;

            public HorizonEntry(
                string venueId,
                VenuePresetKind kind,
                bool fogEnabled,
                FogMode fogMode,
                Color fogColor,
                float fogStart,
                float fogEnd,
                float softStartMax,
                float softStartPrefer,
                float softEndPrefer,
                bool bandEnabled,
                float bandRadius,
                float bandY,
                float bandHeight,
                float bandAlpha,
                Color bandTint,
                int extraHeightBands,
                float camFarMin,
                ComposeMode compose,
                string notes)
            {
                VenueId = venueId;
                Kind = kind;
                FogEnabled = fogEnabled;
                FogMode = fogMode;
                FogColor = fogColor;
                FogStart = fogStart;
                FogEnd = fogEnd;
                SoftStartMax = softStartMax;
                SoftStartPrefer = softStartPrefer;
                SoftEndPrefer = softEndPrefer;
                BandEnabled = bandEnabled;
                BandRadius = bandRadius;
                BandY = bandY;
                BandHeight = bandHeight;
                BandAlpha = bandAlpha;
                BandTint = bandTint;
                ExtraHeightBands = extraHeightBands;
                CamFarMin = camFarMin;
                Compose = compose;
                Notes = notes;
            }
        }

        private struct FogSnapshot
        {
            public bool Has;
            public bool Fog;
            public FogMode Mode;
            public Color Color;
            public float Start;
            public float End;
            public float Density;
        }

        /// <summary>Seven flagship primaries only — paused 8 non-flagship courts are never retuned.</summary>
        public static readonly HorizonEntry[] FlagshipHorizons =
        {
            // Indoor — bowl haze into dark ceiling (IndoorArenaAtmosphere owns base fog).
            new HorizonEntry(
                "indoor", VenuePresetKind.Indoor,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: new Color(0.031f, 0.039f, 0.078f),
                fogStart: 4.5f, fogEnd: 78f,
                softStartMax: 8f, softStartPrefer: 4.5f, softEndPrefer: 78f,
                bandEnabled: true, bandRadius: 26f, bandY: 11.5f, bandHeight: 9.5f, bandAlpha: 0.18f,
                bandTint: new Color(0.10f, 0.14f, 0.22f, 1f),
                extraHeightBands: 1, camFarMin: 120f,
                compose: ComposeMode.SoftNudge,
                notes: "NBA bowl: soft upper haze into ceiling; compose with IndoorArenaAtmosphere fog"),

            // theater90s — cool blue-gray continuous smoke (TheaterHazeVeil already exists — we add far rim only).
            new HorizonEntry(
                "theater90s", VenuePresetKind.Theater90s,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: new Color(0.106f, 0.149f, 0.212f),
                fogStart: 4.0f, fogEnd: 32f,
                softStartMax: 8f, softStartPrefer: 4.0f, softEndPrefer: 32f,
                bandEnabled: true, bandRadius: 22f, bandY: 10.5f, bandHeight: 8.5f, bandAlpha: 0.22f,
                bandTint: new Color(0.14f, 0.18f, 0.26f, 1f),
                extraHeightBands: 1, camFarMin: 100f,
                compose: ComposeMode.SoftNudge,
                notes: "90s theater: far-rim cool haze; does not replace TheaterHazeVeil / GRK-07 volumetric"),

            // lunarCrater — intentional vacuum (Aesthetics exception). No atmospheric fog, no band.
            new HorizonEntry(
                "lunarCrater", VenuePresetKind.LunarCrater,
                fogEnabled: false, fogMode: FogMode.Linear,
                fogColor: new Color(0.004f, 0.004f, 0.012f),
                fogStart: 40f, fogEnd: 400f,
                softStartMax: 999f, softStartPrefer: 40f, softEndPrefer: 400f,
                bandEnabled: false, bandRadius: 120f, bandY: 4f, bandHeight: 10f, bandAlpha: 0f,
                bandTint: new Color(0.01f, 0.01f, 0.02f, 1f),
                extraHeightBands: 0, camFarMin: 520f,
                compose: ComposeMode.VacuumLeave,
                notes: "Lunar vacuum exception — fog stays OFF; no haze band (space black skybox)"),

            // flowerCourt — Tianshan snow-mountain air perspective (not vacuum dome).
            new HorizonEntry(
                "flowerCourt", VenuePresetKind.FlowerCourt,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: Hex(0x879eab),
                fogStart: 12f, fogEnd: 195f,
                softStartMax: 16f, softStartPrefer: 12f, softEndPrefer: 195f,
                bandEnabled: true, bandRadius: 115f, bandY: 14f, bandHeight: 34f, bandAlpha: 0.22f,
                bandTint: Hex(0x9aafbd),
                extraHeightBands: 2, camFarMin: 420f,
                compose: ComposeMode.AssertBaseline,
                notes: "Tianshan: snow-line haze blends peaks into AlpineSky; start≤16 craft rule"),

            // walkingCastle — cloud-sea horizon into WalkingCastleSky (keep band whisper-soft; avoid hard fog wall).
            new HorizonEntry(
                "walkingCastle", VenuePresetKind.WalkingCastle,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: Hex(0xa8b5b6),
                fogStart: 12f, fogEnd: 380f,
                softStartMax: 16f, softStartPrefer: 12f, softEndPrefer: 380f,
                bandEnabled: true, bandRadius: 180f, bandY: 4f, bandHeight: 48f, bandAlpha: 0.14f,
                bandTint: Hex(0xc5d0d2),
                extraHeightBands: 2, camFarMin: 520f,
                compose: ComposeMode.SoftNudge,
                notes: "Castle cloud-sea: whisper-soft horizon band into WalkingCastleSky; smoke left to AGY controller"),

            // rainforest — Progressive day fogStart≈28 is vacuum risk; soft-clamp to ≤16.
            new HorizonEntry(
                "rainforest", VenuePresetKind.Rainforest,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: Hex(0x998c64),
                fogStart: 12f, fogEnd: 96f,
                softStartMax: 16f, softStartPrefer: 12f, softEndPrefer: 96f,
                bandEnabled: true, bandRadius: 82f, bandY: 11f, bandHeight: 28f, bandAlpha: 0.20f,
                bandTint: Hex(0xa89a6e),
                extraHeightBands: 2, camFarMin: 220f,
                compose: ComposeMode.SoftNudge,
                notes: "Rainforest: soft-clamp Progressive fogStart 28→≤16; distant canopy mist band"),

            // christmasEve — forest sea into cool winter sky (Progressive owns night/storm fog).
            new HorizonEntry(
                "christmasEve", VenuePresetKind.ChristmasEve,
                fogEnabled: true, fogMode: FogMode.Linear,
                fogColor: Hex(0x8897b4),
                fogStart: 9.5f, fogEnd: 118f,
                softStartMax: 16f, softStartPrefer: 9.5f, softEndPrefer: 110f,
                bandEnabled: true, bandRadius: 100f, bandY: 8f, bandHeight: 30f, bandAlpha: 0.20f,
                bandTint: Hex(0x97a4bd),
                extraHeightBands: 2, camFarMin: 260f,
                compose: ComposeMode.SoftNudge,
                notes: "Christmas forest-sea haze; sync band to Progressive fogColor, clamp start≤16"),
        };

        private VenuePresetManager manager;
        private VenuePresetKind lastApplied = (VenuePresetKind)(-1);
        private HorizonEntry lastEntry;
        private bool hasLastEntry;
        private FogSnapshot enterSnapshot;
        private GameObject bandRoot;
        private Material bandMaterialShared;
        private readonly Material[] bandMaterials = new Material[4];
        private float scrollClock;
        private bool forceReapply;
        private bool appliedThisVenue;

        public VenuePresetKind LastAppliedVenue => lastApplied;
        public bool HasManager => manager != null;
        public int ApplyCount { get; private set; }
        public bool BandActive => bandRoot != null && bandRoot.activeSelf;
        public int BandSegmentCount { get; private set; }
        public string LastNotes { get; private set; } = "";
        public ComposeMode LastCompose { get; private set; }
        public float LastFogStart { get; private set; }
        public float LastFogEnd { get; private set; }
        public bool LastFogEnabled { get; private set; }
        public GameObject BandRoot => bandRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<FlagshipHorizonFogEnhancer>() != null) return;
            var host = new GameObject("FlagshipHorizonFogEnhancer");
            DontDestroyOnLoad(host);
            host.AddComponent<FlagshipHorizonFogEnhancer>();
        }

        private void OnEnable()
        {
            ResolveManager();
            forceReapply = true;
        }

        private void OnDisable()
        {
            LeaveVenue(restoreFog: true);
        }

        private void LateUpdate()
        {
            ResolveManager();
            if (manager == null) return;

            VenuePresetKind active = manager.ActiveVenue;
            bool changed = active != lastApplied || forceReapply;
            bool frozen = GrkVenueFxLifecycle.IsGameplayFrozenInScene(); // PIT-02

            if (changed)
            {
                forceReapply = false;
                ApplyNow(active, quiet: false);
                return;
            }

            if (!hasLastEntry) return;

            // Pause: freeze scroll animation; keep static band + fog as-is.
            if (frozen) return;

            TickCompose(lastEntry, quiet: true);
        }

        public void RequestReapply()
        {
            forceReapply = true;
        }

        /// <summary>Verifier override — activate profile without needing VenuePresetManager.</summary>
        public bool ForceActivateForVerify(VenuePresetKind kind, bool quiet = false)
        {
            return ApplyNow(kind, quiet);
        }

        public bool ApplyNow(VenuePresetKind kind, bool quiet = false)
        {
            if (hasLastEntry && appliedThisVenue && kind != lastApplied)
                LeaveVenue(restoreFog: true);

            lastApplied = kind;
            if (!TryGet(kind, out var entry))
            {
                LeaveVenue(restoreFog: true);
                hasLastEntry = false;
                LastNotes = "skip non-flagship / no horizon retune";
                LastCompose = ComposeMode.AssertBaseline;
                if (!quiet)
                    Debug.Log($"[GRK-24] skip non-flagship venue {kind}");
                return false;
            }

            if (!enterSnapshot.Has)
                enterSnapshot = CaptureFog();

            lastEntry = entry;
            hasLastEntry = true;
            LastNotes = entry.Notes;
            LastCompose = entry.Compose;
            appliedThisVenue = true;

            ApplyEntry(entry, quiet);
            ApplyCount++;
            return true;
        }

        public static bool TryGet(VenuePresetKind kind, out HorizonEntry entry)
        {
            for (int i = 0; i < FlagshipHorizons.Length; i++)
            {
                if (FlagshipHorizons[i].Kind == kind)
                {
                    entry = FlagshipHorizons[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static bool IsFlagship(VenuePresetKind kind) => TryGet(kind, out _);

        public static int FlagshipCount => FlagshipHorizons.Length;

        /// <summary>True when a mesh is an open cylinder band (not a sphere dome).</summary>
        public static bool IsOpenCylinderBandMesh(Mesh mesh)
        {
            if (mesh == null) return false;
            var verts = mesh.vertices;
            if (verts == null || verts.Length < 8) return false;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            float maxR = 0f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
                float r = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                if (r > maxR) maxR = r;
            }
            float height = maxY - minY;
            // Sphere dome would have comparable height to diameter; open band is short vs radius.
            return height > 0.01f && maxR > 0.5f && height < maxR * 1.35f;
        }

        private void ApplyEntry(in HorizonEntry entry, bool quiet)
        {
            EnsureCamFar(entry.CamFarMin);

            switch (entry.Compose)
            {
                case ComposeMode.VacuumLeave:
                    RenderSettings.fog = false;
                    HideBand();
                    LastFogEnabled = false;
                    LastFogStart = RenderSettings.fogStartDistance;
                    LastFogEnd = RenderSettings.fogEndDistance;
                    break;

                case ComposeMode.AssertBaseline:
                    ApplyBaselineFog(entry);
                    RebuildBand(entry);
                    SoftClampFog(entry);
                    SyncBandToLiveFog(entry, animate: !quiet);
                    break;

                default: // SoftNudge
                    // Do not stomp Progressive / Arena colors — only clamp vacuum-risk distances,
                    // then seed a band that tracks live fogColor.
                    SoftClampFog(entry);
                    RebuildBand(entry);
                    SyncBandToLiveFog(entry, animate: !quiet);
                    break;
            }

            LastFogEnabled = RenderSettings.fog;
            LastFogStart = RenderSettings.fogStartDistance;
            LastFogEnd = RenderSettings.fogEndDistance;

            if (!quiet)
            {
                Debug.Log(
                    $"[GRK-24] horizon {entry.VenueId} compose={entry.Compose} fog={RenderSettings.fog} " +
                    $"start={RenderSettings.fogStartDistance:F1} end={RenderSettings.fogEndDistance:F1} " +
                    $"band={(BandActive ? BandSegmentCount : 0)} — {entry.Notes}");
            }
        }

        private void TickCompose(in HorizonEntry entry, bool quiet)
        {
            EnsureCamFar(entry.CamFarMin);

            if (entry.Compose == ComposeMode.VacuumLeave)
            {
                if (RenderSettings.fog)
                    RenderSettings.fog = false;
                if (BandActive) HideBand();
                scrollClock = 0f;
                LastFogEnabled = false;
                return;
            }

            if (entry.Compose == ComposeMode.AssertBaseline)
            {
                // Re-assert baseline lightly if something else drifted fogStart into vacuum range.
                SoftClampFog(entry);
                if (!BandActive && entry.BandEnabled) RebuildBand(entry);
            }
            else
            {
                SoftClampFog(entry);
                if (!BandActive && entry.BandEnabled) RebuildBand(entry);
            }

            scrollClock += Time.deltaTime;
            SyncBandToLiveFog(entry, animate: true);
            LastFogEnabled = RenderSettings.fog;
            LastFogStart = RenderSettings.fogStartDistance;
            LastFogEnd = RenderSettings.fogEndDistance;
        }

        private static void ApplyBaselineFog(in HorizonEntry entry)
        {
            RenderSettings.fog = entry.FogEnabled;
            if (!entry.FogEnabled) return;
            RenderSettings.fogMode = entry.FogMode;
            RenderSettings.fogColor = entry.FogColor;
            RenderSettings.fogStartDistance = entry.FogStart;
            RenderSettings.fogEndDistance = entry.FogEnd;
        }

        /// <summary>
        /// Craft-guide clamp: outdoor fog.near should stay in ~2.5–18m (except lunar vacuum).
        /// Pulls Progressive rainforest day start≈28 down without rewriting Progressive files.
        /// </summary>
        private static void SoftClampFog(in HorizonEntry entry)
        {
            if (!entry.FogEnabled && entry.Compose == ComposeMode.VacuumLeave)
            {
                RenderSettings.fog = false;
                return;
            }

            if (!RenderSettings.fog)
            {
                // SoftNudge on outdoor: if fog was cleared unexpectedly, restore prefer.
                if (entry.Compose != ComposeMode.VacuumLeave && entry.FogEnabled)
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = entry.FogMode;
                    if (RenderSettings.fogColor.a <= 0.001f && RenderSettings.fogColor.maxColorComponent <= 0.001f)
                        RenderSettings.fogColor = entry.FogColor;
                    RenderSettings.fogStartDistance = entry.SoftStartPrefer;
                    RenderSettings.fogEndDistance = entry.SoftEndPrefer;
                }
                return;
            }

            float start = RenderSettings.fogStartDistance;
            float end = RenderSettings.fogEndDistance;

            if (start > entry.SoftStartMax)
                start = Mathf.Lerp(start, entry.SoftStartPrefer, 0.85f);
            else if (entry.Compose == ComposeMode.AssertBaseline && Mathf.Abs(start - entry.FogStart) > 0.5f)
                start = Mathf.Lerp(start, entry.FogStart, 0.35f);

            if (entry.SoftEndPrefer > 1f && end > 0f)
            {
                // Keep far end from collapsing too short (would silhouette-cut mountains).
                if (end < entry.SoftEndPrefer * 0.55f)
                    end = Mathf.Lerp(end, entry.SoftEndPrefer, 0.5f);
            }

            if (end <= start + 4f)
                end = start + 4f;

            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
        }

        private void RebuildBand(in HorizonEntry entry)
        {
            if (!entry.BandEnabled)
            {
                HideBand();
                return;
            }

            EnsureBandRoot();
            // Clear previous segments
            for (int i = bandRoot.transform.childCount - 1; i >= 0; i--)
                DestroySafe(bandRoot.transform.GetChild(i).gameObject);

            BandSegmentCount = 0;
            int segments = 1 + Mathf.Clamp(entry.ExtraHeightBands, 0, 3);
            for (int s = 0; s < segments; s++)
            {
                float t = segments == 1 ? 0f : s / (float)(segments - 1);
                float y = entry.BandY + t * entry.BandHeight * 0.55f;
                float height = entry.BandHeight * Mathf.Lerp(1f, 0.72f, t);
                float radius = entry.BandRadius * Mathf.Lerp(1f, 1.08f, t);
                float alpha = entry.BandAlpha * Mathf.Lerp(1f, 0.42f, t);

                var go = new GameObject($"HorizonBand_{s}");
                go.transform.SetParent(bandRoot.transform, false);
                go.transform.position = new Vector3(0f, y, 0f);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = BuildOpenCylinderBand(radius, height, 48);

                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = GetBandMaterial(s, entry.BandTint, alpha);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                BandSegmentCount++;
            }

            if (!bandRoot.activeSelf) bandRoot.SetActive(true);
        }

        private void SyncBandToLiveFog(in HorizonEntry entry, bool animate)
        {
            if (!BandActive || bandRoot == null) return;
            Color live = RenderSettings.fog ? RenderSettings.fogColor : entry.BandTint;
            // Mix profile tint with live fog so Progressive night/storm reads on the band.
            Color tint = Color.Lerp(entry.BandTint, live, 0.65f);
            tint.a = 1f;

            float scroll = animate ? scrollClock : 0f;
            var renderers = bandRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mat = renderers[i] != null ? renderers[i].sharedMaterial : null;
                if (mat == null) continue;
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Scroll")) mat.SetFloat("_Scroll", scroll + i * 0.37f);
                // Keep per-segment alpha from rebuild; only refresh tint/scroll here.
            }
        }

        private Material GetBandMaterial(int index, Color tint, float alpha)
        {
            EnsureBandShaderMaterial();
            index = Mathf.Clamp(index, 0, bandMaterials.Length - 1);
            if (bandMaterials[index] == null)
                bandMaterials[index] = new Material(bandMaterialShared);

            var mat = bandMaterials[index];
            mat.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 1f));
            mat.SetFloat("_Alpha", Mathf.Clamp01(alpha));
            mat.SetFloat("_EdgeSoftness", 0.42f);
            mat.SetFloat("_NoiseStrength", 0.18f);
            mat.SetFloat("_Scroll", 0f);
            mat.renderQueue = 3100 + index;
            return mat;
        }

        private void EnsureBandShaderMaterial()
        {
            if (bandMaterialShared != null) return;
            var shader = Resources.Load<Shader>("AiBA/Shaders/AiBAFlagshipHorizonHaze")
                         ?? Shader.Find(HazeShaderName)
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Transparent");
            bandMaterialShared = new Material(shader);
            if (bandMaterialShared.HasProperty("_Color"))
                bandMaterialShared.SetColor("_Color", Color.white);
        }

        private void EnsureBandRoot()
        {
            if (bandRoot != null) return;
            bandRoot = new GameObject(BandRootName);
            bandRoot.transform.SetParent(transform, false);
        }

        private void HideBand()
        {
            if (bandRoot == null)
            {
                BandSegmentCount = 0;
                return;
            }
            GrkVenueFxLifecycle.HideRoot(bandRoot);
            BandSegmentCount = 0;
        }

        private void LeaveVenue(bool restoreFog)
        {
            HideBand();
            if (restoreFog && enterSnapshot.Has)
                RestoreFog(enterSnapshot);
            enterSnapshot = default;
            appliedThisVenue = false;
            scrollClock = 0f;
        }

        private static FogSnapshot CaptureFog()
        {
            return new FogSnapshot
            {
                Has = true,
                Fog = RenderSettings.fog,
                Mode = RenderSettings.fogMode,
                Color = RenderSettings.fogColor,
                Start = RenderSettings.fogStartDistance,
                End = RenderSettings.fogEndDistance,
                Density = RenderSettings.fogDensity
            };
        }

        private static void RestoreFog(in FogSnapshot snap)
        {
            if (!snap.Has) return;
            RenderSettings.fog = snap.Fog;
            RenderSettings.fogMode = snap.Mode;
            RenderSettings.fogColor = snap.Color;
            RenderSettings.fogStartDistance = snap.Start;
            RenderSettings.fogEndDistance = snap.End;
            RenderSettings.fogDensity = snap.Density;
        }

        private static void EnsureCamFar(float minFar)
        {
            if (minFar <= 1f) return;
            Camera cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            if (cam == null) return;
            if (cam.farClipPlane < minFar)
                cam.farClipPlane = minFar;
        }

        private void ResolveManager()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
        }

        /// <summary>
        /// Open cylinder wall (no caps) — soft horizon ring, explicitly NOT a sphere dome.
        /// </summary>
        public static Mesh BuildOpenCylinderBand(float radius, float height, int segments)
        {
            segments = Mathf.Clamp(segments, 12, 96);
            radius = Mathf.Max(0.5f, radius);
            height = Mathf.Max(0.25f, height);
            float half = height * 0.5f;

            var mesh = new Mesh { name = "GRK24_OpenHorizonBand" };
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * radius;
                float z = Mathf.Sin(ang) * radius;
                int i0 = i * 2;
                verts[i0] = new Vector3(x, -half, z);
                verts[i0 + 1] = new Vector3(x, half, z);
                uvs[i0] = new Vector2(u, 0f);
                uvs[i0 + 1] = new Vector2(u, 1f);
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                // outward
                tris[t++] = i0; tris[t++] = i1; tris[t++] = i2;
                tris[t++] = i1; tris[t++] = i3; tris[t++] = i2;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            // Double-sided via Cull Off in shader; normals optional.
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Color Hex(int hex)
        {
            float r = ((hex >> 16) & 0xFF) / 255f;
            float g = ((hex >> 8) & 0xFF) / 255f;
            float b = (hex & 0xFF) / 255f;
            return new Color(r, g, b, 1f);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
