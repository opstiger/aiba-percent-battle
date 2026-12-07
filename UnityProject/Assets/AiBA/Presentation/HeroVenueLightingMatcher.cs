using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-17 · Exclusive 7-flagship hero lighting matcher.
    /// Tweaks <c>AiBA/HeroCharacter</c> Rim / Wrap / Fill / GroundBounce at runtime from
    /// per-venue profiles + live key-light color temperature, ambient hemisphere, and fog,
    /// so star30 blends into snow / rainforest / lunar / NBA without rewriting the shader core
    /// (PIT-04). Composes with GRK-05 venue grade — character-side only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroVenueLightingMatcher : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16";
        public const string HeroShaderName = "AiBA/HeroCharacter";

        // AGY-S10 authored defaults on star30_Albedo / star30b_Mat
        public static readonly HeroShadeDefaults Baseline = new HeroShadeDefaults(
            wrapStrength: 0.24f,
            rimStrength: 0.52f,
            fillStrength: 0.22f,
            groundBounce: 0.16f,
            rimColor: new Color(1.0f, 0.94f, 0.84f, 1f),
            fillColor: new Color(0.64f, 0.78f, 0.96f, 1f),
            groundColor: new Color(0.76f, 0.58f, 0.36f, 1f),
            roughness: 0.72f);

        public readonly struct HeroShadeDefaults
        {
            public readonly float WrapStrength;
            public readonly float RimStrength;
            public readonly float FillStrength;
            public readonly float GroundBounce;
            public readonly Color RimColor;
            public readonly Color FillColor;
            public readonly Color GroundColor;
            public readonly float Roughness;

            public HeroShadeDefaults(
                float wrapStrength,
                float rimStrength,
                float fillStrength,
                float groundBounce,
                Color rimColor,
                Color fillColor,
                Color groundColor,
                float roughness)
            {
                WrapStrength = wrapStrength;
                RimStrength = rimStrength;
                FillStrength = fillStrength;
                GroundBounce = groundBounce;
                RimColor = rimColor;
                FillColor = fillColor;
                GroundColor = groundColor;
                Roughness = roughness;
            }
        }

        /// <summary>Per-flagship character-side targets. Absolute props, not GRK-05 light intensities.</summary>
        public readonly struct MatchEntry
        {
            public readonly string VenueId;
            public readonly VenuePresetKind Kind;
            public readonly float WrapStrength;
            public readonly float RimStrength;
            public readonly float FillStrength;
            public readonly float GroundBounce;
            public readonly Color RimColor;
            public readonly Color FillColor;
            public readonly Color GroundColor;
            public readonly float Roughness;
            public readonly string Notes;

            public MatchEntry(
                string venueId,
                VenuePresetKind kind,
                float wrapStrength,
                float rimStrength,
                float fillStrength,
                float groundBounce,
                Color rimColor,
                Color fillColor,
                Color groundColor,
                float roughness,
                string notes)
            {
                VenueId = venueId;
                Kind = kind;
                WrapStrength = wrapStrength;
                RimStrength = rimStrength;
                FillStrength = fillStrength;
                GroundBounce = groundBounce;
                RimColor = rimColor;
                FillColor = fillColor;
                GroundColor = groundColor;
                Roughness = roughness;
                Notes = notes;
            }
        }

        public static readonly MatchEntry[] FlagshipMatches =
        {
            // indoor NBA bowl — warm key rim up a touch, maple bounce, keep wrap near baseline
            new MatchEntry(
                "indoor", VenuePresetKind.Indoor,
                wrapStrength: 0.22f, rimStrength: 0.58f, fillStrength: 0.26f, groundBounce: 0.18f,
                rimColor: new Color(1.00f, 0.95f, 0.86f, 1f),
                fillColor: new Color(0.58f, 0.72f, 0.94f, 1f),
                groundColor: new Color(0.78f, 0.58f, 0.34f, 1f),
                roughness: 0.70f,
                notes: "NBA maple: slight rim/fill for arena bowl, warm hardwood bounce"),

            // theater90s — open wrap so jersey folds leave dead blacks; amber stage rim
            new MatchEntry(
                "theater90s", VenuePresetKind.Theater90s,
                wrapStrength: 0.30f, rimStrength: 0.64f, fillStrength: 0.30f, groundBounce: 0.14f,
                rimColor: new Color(1.00f, 0.88f, 0.70f, 1f),
                fillColor: new Color(0.55f, 0.68f, 0.92f, 1f),
                groundColor: new Color(0.55f, 0.42f, 0.30f, 1f),
                roughness: 0.74f,
                notes: "Amber stage rim + open wrap against crushed VIP blacks"),

            // lunarCrater — hard vacuum key: less wrap, strong cool rim, almost no ground bounce
            new MatchEntry(
                "lunarCrater", VenuePresetKind.LunarCrater,
                wrapStrength: 0.14f, rimStrength: 0.78f, fillStrength: 0.10f, groundBounce: 0.04f,
                rimColor: new Color(0.92f, 0.96f, 1.00f, 1f),
                fillColor: new Color(0.45f, 0.55f, 0.78f, 1f),
                groundColor: new Color(0.42f, 0.44f, 0.48f, 1f),
                roughness: 0.78f,
                notes: "Apollo vacuum: hard key, cool rim, suppress regolith bounce wash"),

            // flowerCourt / Tianshan — highland sun + meadow bounce
            new MatchEntry(
                "flowerCourt", VenuePresetKind.FlowerCourt,
                wrapStrength: 0.26f, rimStrength: 0.46f, fillStrength: 0.20f, groundBounce: 0.24f,
                rimColor: new Color(1.00f, 0.96f, 0.88f, 1f),
                fillColor: new Color(0.70f, 0.84f, 0.96f, 1f),
                groundColor: new Color(0.55f, 0.62f, 0.28f, 1f),
                roughness: 0.70f,
                notes: "Meadow bounce up, rim tempered so highland whites don't plate jersey"),

            // walkingCastle — soft pasture fill under hull shadow
            new MatchEntry(
                "walkingCastle", VenuePresetKind.WalkingCastle,
                wrapStrength: 0.27f, rimStrength: 0.50f, fillStrength: 0.28f, groundBounce: 0.17f,
                rimColor: new Color(1.00f, 0.94f, 0.86f, 1f),
                fillColor: new Color(0.62f, 0.76f, 0.92f, 1f),
                groundColor: new Color(0.48f, 0.52f, 0.34f, 1f),
                roughness: 0.72f,
                notes: "Pasture soft fill + mild wrap under castle hull shadow"),

            // rainforest — characters crush under canopy: MORE wrap/fill, softer rim, leaf bounce
            new MatchEntry(
                "rainforest", VenuePresetKind.Rainforest,
                wrapStrength: 0.40f, rimStrength: 0.34f, fillStrength: 0.48f, groundBounce: 0.22f,
                rimColor: new Color(0.92f, 0.95f, 0.78f, 1f),
                fillColor: new Color(0.55f, 0.78f, 0.62f, 1f),
                groundColor: new Color(0.36f, 0.42f, 0.18f, 1f),
                roughness: 0.76f,
                notes: "Canopy lift: wrap/fill up, cool-green fill, leaf-litter bounce"),

            // christmasEve — snow wash: LESS wrap/rim/bounce, cooler rim so jersey isn't chalk
            new MatchEntry(
                "christmasEve", VenuePresetKind.ChristmasEve,
                wrapStrength: 0.14f, rimStrength: 0.32f, fillStrength: 0.16f, groundBounce: 0.06f,
                rimColor: new Color(0.88f, 0.92f, 1.00f, 1f),
                fillColor: new Color(0.58f, 0.70f, 0.92f, 1f),
                groundColor: new Color(0.72f, 0.78f, 0.88f, 1f),
                roughness: 0.74f,
                notes: "Snow wash-out: cut wrap/rim/bounce, cool rim against high ambient"),
        };

        private static readonly int IdWrap = Shader.PropertyToID("_WrapStrength");
        private static readonly int IdRimStrength = Shader.PropertyToID("_RimStrength");
        private static readonly int IdFillStrength = Shader.PropertyToID("_FillStrength");
        private static readonly int IdGroundBounce = Shader.PropertyToID("_GroundBounce");
        private static readonly int IdRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int IdFillColor = Shader.PropertyToID("_FillColor");
        private static readonly int IdGroundColor = Shader.PropertyToID("_GroundColor");
        private static readonly int IdRoughness = Shader.PropertyToID("_Roughness");

        private VenuePresetManager manager;
        private VenuePresetKind lastApplied = (VenuePresetKind)(-1);
        private bool forceReapply;
        private MaterialPropertyBlock block;
        private readonly List<Renderer> heroRenderers = new List<Renderer>(16);
        private int rescanCooldown;
        private HeroShadeDefaults lastAppliedShade = Baseline;

        private MaterialPropertyBlock Block =>
            block ??= new MaterialPropertyBlock();

        public VenuePresetKind LastAppliedVenue => lastApplied;
        public bool HasManager => manager != null;
        public int ApplyCount { get; private set; }
        public int BoundRendererCount => heroRenderers.Count;
        public bool IsMatchedFlagship => FlagshipLightingCalibrationProfile.IsFlagship(lastApplied);
        public HeroShadeDefaults LastAppliedShade => lastAppliedShade;
        public string LastNotes { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<HeroVenueLightingMatcher>() != null) return;
            var host = new GameObject("HeroVenueLightingMatcher");
            DontDestroyOnLoad(host);
            host.AddComponent<HeroVenueLightingMatcher>();
        }

        private void OnEnable()
        {
            ResolveManager();
            forceReapply = true;
            rescanCooldown = 0;
        }

        private void LateUpdate()
        {
            ResolveManager();
            bool frozen = GrkVenueFxLifecycle.IsGameplayFrozenInScene(); // GRK-22 / PIT-02 / MARVIS-23 P0

            if (manager == null)
            {
                // Still allow ForceApply when a verifier set lastApplied without a manager.
                if (!frozen && forceReapply && FlagshipLightingCalibrationProfile.IsFlagship(lastApplied))
                {
                    forceReapply = false;
                    RescanHeroRenderers();
                    ApplyShadeFor(lastApplied, quiet: false);
                }
                return;
            }

            VenuePresetKind active = manager.ActiveVenue;
            bool changed = active != lastApplied || forceReapply;
            if (changed)
            {
                forceReapply = false;
                RescanHeroRenderers();
                rescanCooldown = 30;
                ApplyShadeFor(active, quiet: false);
                return;
            }

            // Pause: freeze MPB rewrite + periodic FindObjects rescans (MARVIS-23).
            if (frozen) return;

            if (rescanCooldown <= 0)
            {
                RescanHeroRenderers();
                rescanCooldown = 30;
            }
            else rescanCooldown--;

            if (FlagshipLightingCalibrationProfile.IsFlagship(active) && heroRenderers.Count > 0)
            {
                // Re-assert MPB — other systems may clear property blocks.
                ApplyShadeFor(active, quiet: true);
            }
        }

        public void RequestReapply()
        {
            forceReapply = true;
            rescanCooldown = 0;
        }

        /// <summary>Public entry for verifier / smoke — applies character match for a venue immediately.</summary>
        public bool ApplyNow(VenuePresetKind kind, bool quiet = false)
        {
            RescanHeroRenderers();
            return ApplyShadeFor(kind, quiet);
        }

        /// <summary>Verifier helper: bind explicit renderers (e.g. freshly spawned star30) then apply.</summary>
        public bool ForceApplyForVerify(VenuePresetKind kind, IEnumerable<Renderer> renderers, bool quiet = false)
        {
            heroRenderers.Clear();
            if (renderers != null)
            {
                foreach (var r in renderers)
                {
                    if (r != null && IsHeroRenderer(r) && !heroRenderers.Contains(r))
                        heroRenderers.Add(r);
                }
            }
            if (heroRenderers.Count == 0 && renderers != null)
            {
                // Accept any renderer that has material slots — verifier may assign shader after spawn.
                foreach (var r in renderers)
                {
                    if (r != null && !heroRenderers.Contains(r))
                        heroRenderers.Add(r);
                }
            }
            return ApplyShadeFor(kind, quiet);
        }

        public static bool TryGet(VenuePresetKind kind, out MatchEntry entry)
        {
            for (int i = 0; i < FlagshipMatches.Length; i++)
            {
                if (FlagshipMatches[i].Kind == kind)
                {
                    entry = FlagshipMatches[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static bool IsFlagship(VenuePresetKind kind) => TryGet(kind, out _);

        private bool ApplyShadeFor(VenuePresetKind kind, bool quiet)
        {
            lastApplied = kind;
            if (!TryGet(kind, out var entry))
            {
                // Non-flagship: restore baseline so outdoor secondary courts aren't retuned (rule 0.5).
                var restored = BlendWithScene(Baseline, kind);
                PushToRenderers(restored);
                lastAppliedShade = restored;
                LastNotes = "baseline-restore (non-flagship)";
                if (!quiet)
                    Debug.Log($"[GRK-17] restore baseline for non-flagship {kind} renderers={heroRenderers.Count}");
                return false;
            }

            var shade = BlendWithScene(FromEntry(entry), kind);
            PushToRenderers(shade);
            lastAppliedShade = shade;
            LastNotes = entry.Notes;
            ApplyCount++;
            if (!quiet)
            {
                Debug.Log(
                    $"[GRK-17] matched {entry.VenueId} renderers={heroRenderers.Count}: " +
                    $"wrap={shade.WrapStrength:F2} rim={shade.RimStrength:F2} fill={shade.FillStrength:F2} " +
                    $"bounce={shade.GroundBounce:F2} — {entry.Notes}");
            }
            return true;
        }

        private static HeroShadeDefaults FromEntry(in MatchEntry e) =>
            new HeroShadeDefaults(
                e.WrapStrength, e.RimStrength, e.FillStrength, e.GroundBounce,
                e.RimColor, e.FillColor, e.GroundColor, e.Roughness);

        /// <summary>
        /// Dynamic nudge from live key-light colour temperature, ambient hemisphere luminance,
        /// and fog density. Profiles stay the primary driver; scene sample only soft-blends.
        /// </summary>
        public static HeroShadeDefaults BlendWithScene(in HeroShadeDefaults profile, VenuePresetKind kind)
        {
            Color keyColor = SampleKeyLightColor();
            float keyTemp = ColorTemperatureProxy(keyColor); // 0=cool .. 1=warm
            float ambientLum = SampleAmbientLuminance();
            float fog = SampleFogDensity01();

            float wrap = profile.WrapStrength;
            float rim = profile.RimStrength;
            float fill = profile.FillStrength;
            float bounce = profile.GroundBounce;

            // Dark ambient → open wrap a bit more (helps rainforest / theater).
            if (ambientLum < 0.22f)
                wrap = Mathf.Clamp(wrap + (0.22f - ambientLum) * 0.35f, 0.08f, 0.48f);
            // Bright ambient (snow / meadow) → pull wrap/rim down so jersey doesn't chalk.
            else if (ambientLum > 0.38f)
            {
                float over = ambientLum - 0.38f;
                wrap = Mathf.Clamp(wrap - over * 0.40f, 0.08f, 0.48f);
                rim = Mathf.Clamp(rim - over * 0.35f, 0.10f, 1.10f);
            }

            // Dense fog → softer fill edge (canopy / Christmas mist).
            if (fog > 0.35f)
                fill = Mathf.Clamp(fill + (fog - 0.35f) * 0.25f, 0.05f, 0.70f);

            // Tint rim toward key light colour temperature.
            Color rimCol = Color.Lerp(profile.RimColor, keyColor, 0.28f);
            rimCol.a = 1f;
            // Cool keys (lunar / snow) keep fill cooler; warm keys push fill slightly amber-opposed.
            Color fillCol = profile.FillColor;
            if (keyTemp < 0.40f)
                fillCol = Color.Lerp(fillCol, new Color(0.55f, 0.68f, 0.95f, 1f), 0.35f);
            else if (keyTemp > 0.65f)
                fillCol = Color.Lerp(fillCol, new Color(0.70f, 0.78f, 0.92f, 1f), 0.20f);

            // Lunar / Christmas already profiled; still clamp bounce under bright fogless sun.
            if (!RenderSettings.fog && ambientLum < 0.15f)
                bounce = Mathf.Min(bounce, 0.08f);

            return new HeroShadeDefaults(
                Mathf.Clamp(wrap, 0.0f, 0.5f),
                Mathf.Clamp(rim, 0.0f, 1.2f),
                Mathf.Clamp(fill, 0.0f, 0.8f),
                Mathf.Clamp(bounce, 0.0f, 0.45f),
                rimCol,
                fillCol,
                profile.GroundColor,
                Mathf.Clamp(profile.Roughness, 0.25f, 0.95f));
        }

        private void PushToRenderers(in HeroShadeDefaults shade)
        {
            for (int i = heroRenderers.Count - 1; i >= 0; i--)
            {
                var r = heroRenderers[i];
                if (r == null)
                {
                    heroRenderers.RemoveAt(i);
                    continue;
                }
                r.GetPropertyBlock(Block);
                block.SetFloat(IdWrap, shade.WrapStrength);
                block.SetFloat(IdRimStrength, shade.RimStrength);
                block.SetFloat(IdFillStrength, shade.FillStrength);
                block.SetFloat(IdGroundBounce, shade.GroundBounce);
                block.SetColor(IdRimColor, shade.RimColor);
                block.SetColor(IdFillColor, shade.FillColor);
                block.SetColor(IdGroundColor, shade.GroundColor);
                block.SetFloat(IdRoughness, shade.Roughness);
                r.SetPropertyBlock(Block);
            }
        }

        /// <summary>Also write onto material instances (verifier path when MPB alone is hard to assert).</summary>
        public static void ApplyDirectToMaterial(Material mat, in HeroShadeDefaults shade)
        {
            if (mat == null) return;
            if (mat.HasProperty(IdWrap)) mat.SetFloat(IdWrap, shade.WrapStrength);
            if (mat.HasProperty(IdRimStrength)) mat.SetFloat(IdRimStrength, shade.RimStrength);
            if (mat.HasProperty(IdFillStrength)) mat.SetFloat(IdFillStrength, shade.FillStrength);
            if (mat.HasProperty(IdGroundBounce)) mat.SetFloat(IdGroundBounce, shade.GroundBounce);
            if (mat.HasProperty(IdRimColor)) mat.SetColor(IdRimColor, shade.RimColor);
            if (mat.HasProperty(IdFillColor)) mat.SetColor(IdFillColor, shade.FillColor);
            if (mat.HasProperty(IdGroundColor)) mat.SetColor(IdGroundColor, shade.GroundColor);
            if (mat.HasProperty(IdRoughness)) mat.SetFloat(IdRoughness, shade.Roughness);
        }

        public static void ApplyBaselineToMaterial(Material mat) => ApplyDirectToMaterial(mat, Baseline);

        private void RescanHeroRenderers()
        {
            heroRenderers.Clear();
            var all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (IsHeroRenderer(all[i]))
                    heroRenderers.Add(all[i]);
            }
        }

        public static bool IsHeroRenderer(Renderer r)
        {
            if (r == null) return false;
            var mats = r.sharedMaterials;
            if (mats == null) return false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m != null && m.shader != null && m.shader.name == HeroShaderName)
                    return true;
            }
            return false;
        }

        private void ResolveManager()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
        }

        private static Color SampleKeyLightColor()
        {
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var key = keyGo.GetComponent<Light>();
                if (key != null && key.enabled) return key.color;
            }
            // Fallback: brightest directional
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light best = null;
            float bestI = -1f;
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null || !l.enabled || l.type != LightType.Directional) continue;
                if (l.intensity > bestI) { bestI = l.intensity; best = l; }
            }
            return best != null ? best.color : new Color(1f, 0.96f, 0.90f, 1f);
        }

        private static float SampleAmbientLuminance()
        {
            Color c;
            if (RenderSettings.ambientMode == AmbientMode.Flat)
                c = RenderSettings.ambientLight;
            else if (RenderSettings.ambientMode == AmbientMode.Trilight)
                c = (RenderSettings.ambientSkyColor + RenderSettings.ambientEquatorColor) * 0.5f;
            else
                c = RenderSettings.ambientSkyColor * Mathf.Max(0.05f, RenderSettings.ambientIntensity);
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        }

        /// <summary>
        /// 0..1 fog amount at hero chest (~1.4m). Linear uses optical depth at that distance;
        /// Exp/Exp2 uses fogDensity. Avoids treating long arena fog spans as "dense canopy".
        /// </summary>
        private static float SampleFogDensity01()
        {
            if (!RenderSettings.fog) return 0f;
            const float sampleDist = 1.4f;
            if (RenderSettings.fogMode == FogMode.Linear)
            {
                float start = RenderSettings.fogStartDistance;
                float end = Mathf.Max(start + 0.01f, RenderSettings.fogEndDistance);
                return Mathf.Clamp01((sampleDist - start) / (end - start));
            }
            if (RenderSettings.fogMode == FogMode.Exponential)
                return Mathf.Clamp01(1f - Mathf.Exp(-RenderSettings.fogDensity * sampleDist));
            // Exp2
            float d = RenderSettings.fogDensity * sampleDist;
            return Mathf.Clamp01(1f - Mathf.Exp(-d * d));
        }

        /// <summary>0 = cool blue, 1 = warm amber. Simple r-b chrominance proxy.</summary>
        private static float ColorTemperatureProxy(Color c)
        {
            float denom = Mathf.Max(0.001f, c.r + c.b);
            return Mathf.Clamp01((c.r - c.b) / denom * 0.5f + 0.5f);
        }
    }
}
