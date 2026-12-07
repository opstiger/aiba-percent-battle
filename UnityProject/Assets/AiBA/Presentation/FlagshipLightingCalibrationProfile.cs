using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-05 · Exclusive per-venue ToneMapping / Key-Fill-Rim / ShadowStrength calibration
    /// for the 7 flagship courts. Does NOT replace <see cref="AiBAFilmicGrade"/> —
    /// it patches fields after AGY's <c>ApplyVenuePreset</c> and tunes scene lights/ambient.
    /// U-COLOR-01: re-assert frozen Web grade.js LOOKS(+modernLook)×toneMappingExposure(0.94)
    /// and environments.js light intensities. No aesthetic bias (golden R8).
    /// </summary>
    public static class FlagshipLightingCalibrationProfile
    {
        public const string WebBaseline = "71d3509 / v2.49.16";

        public readonly struct Entry
        {
            public readonly string VenueId;
            public readonly VenuePresetKind Kind;

            // Tone / grade (applied onto AiBAFilmicGrade fields)
            public readonly float Exposure;
            public readonly float Contrast;
            public readonly float Saturation;
            public readonly float Lift;
            public readonly float ShadowKeep;
            public readonly float ToeEnd;
            public readonly float BloomThreshold;
            public readonly float BloomStrength;
            public readonly bool HighlightsOnly;
            public readonly float Vignette;
            public readonly Vector3 WarmTint;

            // Scene lights (OverheadKeyLight / ArenaCoolFillLight / optional rim/spot)
            public readonly float KeyIntensity;
            public readonly float FillIntensity;
            public readonly float RimIntensity;
            public readonly float ShadowStrength;
            public readonly float AmbientScale;
            public readonly string Notes;

            public Entry(
                string venueId,
                VenuePresetKind kind,
                float exposure,
                float contrast,
                float saturation,
                float lift,
                float shadowKeep,
                float toeEnd,
                float bloomThreshold,
                float bloomStrength,
                bool highlightsOnly,
                float vignette,
                Vector3 warmTint,
                float keyIntensity,
                float fillIntensity,
                float rimIntensity,
                float shadowStrength,
                float ambientScale,
                string notes)
            {
                VenueId = venueId;
                Kind = kind;
                Exposure = exposure;
                Contrast = contrast;
                Saturation = saturation;
                Lift = lift;
                ShadowKeep = shadowKeep;
                ToeEnd = toeEnd;
                BloomThreshold = bloomThreshold;
                BloomStrength = bloomStrength;
                HighlightsOnly = highlightsOnly;
                Vignette = vignette;
                WarmTint = warmTint;
                KeyIntensity = keyIntensity;
                FillIntensity = fillIntensity;
                RimIntensity = rimIntensity;
                ShadowStrength = shadowStrength;
                AmbientScale = ambientScale;
                Notes = notes;
            }
        }

        /// <summary>Ordered 7-flagship table (rule 0.5). Beach and the other 8 courts are intentionally absent.</summary>
        public static readonly Entry[] FlagshipEntries =
        {
            // Values must match AiBAFilmicGrade.ApplyVenuePreset + environments.js (U-COLOR-01).
            new Entry(
                "indoor", VenuePresetKind.Indoor,
                exposure: 0.940f, contrast: 1.20124f, saturation: 1.1394f, lift: -0.009f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.87f, bloomStrength: 0.36f, highlightsOnly: true, vignette: 0.23f,
                warmTint: new Vector3(1.012f, 1.000f, 0.980f),
                // Indoor key is arena grid (ARENA_KEY_I 0.28); OverheadKeyLight used as soft sun .26
                keyIntensity: 0.26f, fillIntensity: 0.25f, rimIntensity: 0f,
                shadowStrength: 0.42f, ambientScale: 1.00f,
                notes: "Web indoor LOOKS×0.94 + sun.I=.26; rim disabled; arena mix separate"),

            new Entry(
                "theater90s", VenuePresetKind.Theater90s,
                exposure: 0.846f, contrast: 1.0764f, saturation: 0.9416f, lift: 0.018f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.84f, bloomStrength: 0.26f, highlightsOnly: true, vignette: 0.30f,
                warmTint: new Vector3(1.020f, 1.003f, 0.974f),
                keyIntensity: 0.38f, fillIntensity: 0.22f, rimIntensity: 0f,
                shadowStrength: 0.36f, ambientScale: 1.00f,
                notes: "Web theater LOOKS×0.94 + sun.I=.38; spot.I=.72 owned by atmosphere"),

            new Entry(
                "lunarCrater", VenuePresetKind.LunarCrater,
                exposure: 0.940f, contrast: 1.12f, saturation: 1.015f, lift: -0.004f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.90f, bloomStrength: 0.31f, highlightsOnly: true, vignette: 0.15f,
                warmTint: new Vector3(1.005f, 1.000f, 1.008f),
                keyIntensity: 2.02f, fillIntensity: 0.08f, rimIntensity: 0f,
                shadowStrength: 0.78f, ambientScale: 1.00f,
                notes: "Web lunar sun.I=2.02 camFill=.08"),

            new Entry(
                "flowerCourt", VenuePresetKind.FlowerCourt,
                exposure: 0.940f, contrast: 1.1008f, saturation: 1.143675f, lift: -0.004f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.88f, bloomStrength: 0.29f, highlightsOnly: true, vignette: 0.12f,
                warmTint: new Vector3(1.005f, 1.000f, 0.990f),
                keyIntensity: 1.42f, fillIntensity: 0.14f, rimIntensity: 0f,
                shadowStrength: 0.42f, ambientScale: 1.00f,
                notes: "Web flower sun.I=1.42 camFill=.14"),

            new Entry(
                "walkingCastle", VenuePresetKind.WalkingCastle,
                exposure: 0.9353f, contrast: 1.1118f, saturation: 0.9964f, lift: 0.004f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.88f, bloomStrength: 0.18f, highlightsOnly: true, vignette: 0.12f,
                warmTint: new Vector3(1.008f, 1.002f, 0.994f),
                keyIntensity: 1.27f, fillIntensity: 0.057f, rimIntensity: 0f,
                shadowStrength: 0.44f, ambientScale: 1.00f,
                notes: "Web castle sun.I=1.27 camFill=.057"),

            new Entry(
                "rainforest", VenuePresetKind.Rainforest,
                exposure: 0.9541f, contrast: 1.065f, saturation: 1.025f, lift: 0.0f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.84f, bloomStrength: 0.33f, highlightsOnly: true, vignette: 0.13f,
                warmTint: new Vector3(1.018f, 1.002f, 0.980f),
                keyIntensity: 1.78f, fillIntensity: 0.12f, rimIntensity: 0f,
                shadowStrength: 0.42f, ambientScale: 1.00f,
                notes: "Web rainforest sun.I=1.78 camFill=.12"),

            new Entry(
                "christmasEve", VenuePresetKind.ChristmasEve,
                exposure: 0.940f, contrast: 1.06f, saturation: 1.03f, lift: -0.002f,
                shadowKeep: 0.32f, toeEnd: 0.26f,
                bloomThreshold: 0.84f, bloomStrength: 0.26f, highlightsOnly: false, vignette: 0.16f,
                warmTint: new Vector3(1.000f, 1.000f, 1.000f),
                keyIntensity: 1.35f, fillIntensity: 0.19f, rimIntensity: 0f,
                shadowStrength: 0.50f, ambientScale: 1.00f,
                notes: "Web outdoor LOOKS fallback + sun.I=1.35"),
        };

        public static bool TryGet(VenuePresetKind kind, out Entry entry)
        {
            for (int i = 0; i < FlagshipEntries.Length; i++)
            {
                if (FlagshipEntries[i].Kind == kind)
                {
                    entry = FlagshipEntries[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static bool TryGet(string venueId, out Entry entry)
        {
            if (string.IsNullOrEmpty(venueId))
            {
                entry = default;
                return false;
            }
            for (int i = 0; i < FlagshipEntries.Length; i++)
            {
                if (FlagshipEntries[i].VenueId == venueId)
                {
                    entry = FlagshipEntries[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static bool IsFlagship(VenuePresetKind kind) => TryGet(kind, out _);

        /// <summary>Patch grade fields only — never rebuilds / replaces the FilmicGrade component (PIT-04).</summary>
        public static void ApplyToGrade(AiBAFilmicGrade grade, in Entry e)
        {
            // U-COLOR-01: unique grade writer is AiBAFilmicGrade.ApplyVenuePreset.
            // Re-assert Web truth via that API; do not invent alternate field sets.
            if (grade == null) return;
            if (!string.IsNullOrEmpty(e.VenueId))
                grade.ApplyVenuePreset(e.VenueId);
        }

        /// <summary>
        /// Tune OverheadKeyLight / ArenaCoolFillLight / TheaterWarmStageSpot (rim) + ambient scale.
        /// Safe no-op when lights are missing (verifier proxy scenes create them).
        /// </summary>
        public static void ApplyToSceneLights(in Entry e)
        {
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var key = keyGo.GetComponent<Light>();
                if (key != null)
                {
                    key.intensity = e.KeyIntensity;
                    if (e.ShadowStrength > 0f)
                        key.shadowStrength = Mathf.Clamp01(e.ShadowStrength);
                }
            }

            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                    fill.intensity = e.FillIntensity;
            }

            // Rim / stage spot — theater & indoor only (IndoorArenaAtmosphere creates TheaterWarmStageSpot / ArenaStageSpot)
            if (e.RimIntensity > 0f)
            {
                ApplyRimIntensity("TheaterWarmStageSpot", e.RimIntensity);
                ApplyRimIntensity("ArenaStageSpot", e.RimIntensity);
                ApplyRimIntensity("TheaterCourtsideWarmFillL", e.FillIntensity > 0f ? Mathf.Max(1.6f, e.FillIntensity * 8f) : 0f);
                ApplyRimIntensity("TheaterCourtsideWarmFillR", e.FillIntensity > 0f ? Mathf.Max(1.6f, e.FillIntensity * 8f) : 0f);
            }

            if (e.AmbientScale > 0f && Mathf.Abs(e.AmbientScale - 1f) > 0.001f)
                ScaleAmbient(e.AmbientScale);
        }

        public static void ApplyFull(AiBAFilmicGrade grade, in Entry e)
        {
            ApplyToGrade(grade, e);
            ApplyToSceneLights(e);
        }

        private static void ApplyRimIntensity(string name, float intensity)
        {
            if (intensity <= 0f) return;
            var go = GameObject.Find(name);
            if (go == null) return;
            var light = go.GetComponent<Light>();
            if (light != null) light.intensity = intensity;
        }

        private static void ScaleAmbient(float scale)
        {
            scale = Mathf.Clamp(scale, 0.4f, 1.8f);
            if (RenderSettings.ambientMode == AmbientMode.Flat)
            {
                RenderSettings.ambientLight = ClampColor(RenderSettings.ambientLight * scale);
            }
            else if (RenderSettings.ambientMode == AmbientMode.Trilight)
            {
                RenderSettings.ambientSkyColor = ClampColor(RenderSettings.ambientSkyColor * scale);
                RenderSettings.ambientEquatorColor = ClampColor(RenderSettings.ambientEquatorColor * scale);
                RenderSettings.ambientGroundColor = ClampColor(RenderSettings.ambientGroundColor * scale);
            }
            else
            {
                RenderSettings.ambientIntensity = Mathf.Clamp(RenderSettings.ambientIntensity * scale, 0.05f, 2.5f);
            }
        }

        private static Color ClampColor(Color c)
        {
            return new Color(
                Mathf.Clamp(c.r, 0f, 2.5f),
                Mathf.Clamp(c.g, 0f, 2.5f),
                Mathf.Clamp(c.b, 0f, 2.5f),
                c.a);
        }
    }
}
