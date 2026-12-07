using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-05 · Exclusive runtime applicator. Auto-mounts after scene load, watches
    /// <see cref="VenuePresetManager.ActiveVenue"/>, and after each flagship switch
    /// patches <see cref="AiBAFilmicGrade"/> + Key/Fill/Rim without editing VenuePresetManager
    /// or rewriting FilmicGrade (PIT-04). Non-flagship venues are left untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlagshipLightingCalibrationApplicator : MonoBehaviour
    {
        private VenuePresetManager manager;
        private VenuePresetKind lastApplied = (VenuePresetKind)(-1);
        private int framesSinceApply;
        private bool forceReapply;

        public VenuePresetKind LastAppliedVenue => lastApplied;
        public bool HasManager => manager != null;
        public int ApplyCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<FlagshipLightingCalibrationApplicator>() != null) return;
            var host = new GameObject("FlagshipLightingCalibrationApplicator");
            DontDestroyOnLoad(host);
            host.AddComponent<FlagshipLightingCalibrationApplicator>();
        }

        private void OnEnable()
        {
            ResolveManager();
            forceReapply = true;
        }

        private void LateUpdate()
        {
            ResolveManager();
            if (manager == null) return;

            VenuePresetKind active = manager.ActiveVenue;
            bool changed = active != lastApplied || forceReapply;
            bool frozen = GrkVenueFxLifecycle.IsGameplayFrozenInScene(); // GRK-22 / PIT-02
            if (!changed)
            {
                // Pause: skip quiet re-apply frames so grade/lights do not keep nudging.
                if (frozen) return;
                // Venue builders sometimes finish lights one frame after ApplyVenue returns.
                if (framesSinceApply >= 0 && framesSinceApply < 3 &&
                    FlagshipLightingCalibrationProfile.IsFlagship(active))
                {
                    ApplyNow(active, quiet: true);
                    framesSinceApply++;
                }
                return;
            }

            forceReapply = false;
            ApplyNow(active, quiet: false);
            framesSinceApply = 0;
        }

        /// <summary>Public entry for verifier / AGY smoke — applies profile for a kind immediately.</summary>
        public bool ApplyNow(VenuePresetKind kind, bool quiet = false)
        {
            lastApplied = kind;
            if (!FlagshipLightingCalibrationProfile.TryGet(kind, out var entry))
            {
                if (!quiet)
                    Debug.Log($"[GRK-05] skip non-flagship venue {kind}");
                return false;
            }

            var grade = EnsureGrade();
            if (grade != null)
                grade.ApplyVenuePreset(entry.VenueId);

            // IndoorArenaAtmosphere already drives a multi-light grid (key≈0.34 + spots).
            // Stomping OverheadKeyLight to the APlus-primary ~1.18 target would wash the bowl —
            // so under a live arena we only patch grade + ambient/fill/rim soft nudges.
            bool arenaLit = IsIndoorArenaLit(kind);
            if (arenaLit)
            {
                FlagshipLightingCalibrationProfile.ApplyToGrade(grade, entry);
                SoftNudgeArenaFill(entry, applyAmbient: !quiet);
            }
            else if (quiet)
            {
                // Re-assert: grade + key/fill/shadow only — skip ambientScale multiply.
                FlagshipLightingCalibrationProfile.ApplyToGrade(grade, entry);
                ApplyLightsNoAmbient(entry);
            }
            else
            {
                FlagshipLightingCalibrationProfile.ApplyFull(grade, entry);
            }

            ApplyCount++;
            if (!quiet)
            {
                Debug.Log(
                    $"[GRK-05] applied {entry.VenueId} mode={(arenaLit ? "grade+arenaNudge" : "full")}: " +
                    $"exposure={entry.Exposure:F2} bloomThr={entry.BloomThreshold:F2} " +
                    $"key={entry.KeyIntensity:F2} fill={entry.FillIntensity:F2} shadow={entry.ShadowStrength:F2} — {entry.Notes}");
            }
            return true;
        }

        /// <summary>Force next LateUpdate to re-read ActiveVenue (after external ApplyVenue).</summary>
        public void RequestReapply()
        {
            forceReapply = true;
            framesSinceApply = 0;
        }

        private void ResolveManager()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
        }

        private static bool IsIndoorArenaLit(VenuePresetKind kind)
        {
            if (kind != VenuePresetKind.Indoor && kind != VenuePresetKind.Theater90s) return false;
            return FindFirstObjectByType<IndoorArenaAtmosphere>() != null;
        }

        private static void SoftNudgeArenaFill(in FlagshipLightingCalibrationProfile.Entry e, bool applyAmbient)
        {
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                    fill.intensity = Mathf.Max(fill.intensity, e.FillIntensity);
            }

            if (e.RimIntensity > 0f)
            {
                SetLightIntensity("TheaterWarmStageSpot", e.RimIntensity);
                SetLightIntensity("ArenaStageSpot", e.RimIntensity);
            }

            if (applyAmbient && Mathf.Abs(e.AmbientScale - 1f) > 0.001f)
                ScaleAmbientOnce(e.AmbientScale);
        }

        private static void ApplyLightsNoAmbient(in FlagshipLightingCalibrationProfile.Entry e)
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
                if (fill != null) fill.intensity = e.FillIntensity;
            }

            if (e.RimIntensity > 0f)
            {
                SetLightIntensity("TheaterWarmStageSpot", e.RimIntensity);
                SetLightIntensity("ArenaStageSpot", e.RimIntensity);
            }
        }

        private static void SetLightIntensity(string name, float intensity)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            var light = go.GetComponent<Light>();
            if (light != null) light.intensity = intensity;
        }

        private static void ScaleAmbientOnce(float scale)
        {
            scale = Mathf.Clamp(scale, 0.4f, 1.8f);
            if (RenderSettings.ambientMode == AmbientMode.Flat)
                RenderSettings.ambientLight = ClampCol(RenderSettings.ambientLight * scale);
            else if (RenderSettings.ambientMode == AmbientMode.Trilight)
            {
                RenderSettings.ambientSkyColor = ClampCol(RenderSettings.ambientSkyColor * scale);
                RenderSettings.ambientEquatorColor = ClampCol(RenderSettings.ambientEquatorColor * scale);
                RenderSettings.ambientGroundColor = ClampCol(RenderSettings.ambientGroundColor * scale);
            }
            else
                RenderSettings.ambientIntensity = Mathf.Clamp(RenderSettings.ambientIntensity * scale, 0.05f, 2.5f);
        }

        private static Color ClampCol(Color c) =>
            new Color(Mathf.Clamp(c.r, 0f, 2.5f), Mathf.Clamp(c.g, 0f, 2.5f), Mathf.Clamp(c.b, 0f, 2.5f), c.a);

        private static AiBAFilmicGrade EnsureGrade()
        {
            Camera cam = Camera.main;
            if (cam == null)
                cam = FindFirstObjectByType<Camera>();
            if (cam == null) return null;
            return cam.GetComponent<AiBAFilmicGrade>() ?? cam.gameObject.AddComponent<AiBAFilmicGrade>();
        }
    }
}
