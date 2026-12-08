using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-18 · Exclusive flagship floor wet/waxed specular tiers (Web floor-reflect.js + outdoor wet/frost).
    /// Runtime-only MaterialPropertyBlock / planar-strength / cheap overlay — never edits dirty mat_*.mat.
    /// Budget: reuse existing half-res AiBAPlanarFloorReflection for indoor/theater only; outdoor uses MPB +
    /// a single transparent Fresnel quad (no SSR / no second planar RT). Composes with GRK-05 grade and
    /// GRK-12 puddles (reads Wet; does not invent a second puddle system).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlagshipFloorGlossPreset : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16";
        public const string CourtReflectiveShader = "AiBA/CourtReflective";

        public enum OverlayMode : byte
        {
            None = 0,
            WetFilm = 1,
            FrostSheen = 2,
            SoftSpec = 3
        }

        public readonly struct GlossEntry
        {
            public readonly string VenueId;
            public readonly VenuePresetKind Kind;
            public readonly float Roughness;
            public readonly float SpecStrength;
            public readonly float SpecPower;
            public readonly float ReflMultiplier;
            public readonly float PlanarStrength;
            public readonly bool EnablePlanar;
            public readonly float StandardGlossiness;
            public readonly float StandardMetallic;
            public readonly OverlayMode Overlay;
            public readonly Color OverlayTint;
            public readonly float OverlayAlpha;
            public readonly string Notes;

            public GlossEntry(
                string venueId,
                VenuePresetKind kind,
                float roughness,
                float specStrength,
                float specPower,
                float reflMultiplier,
                float planarStrength,
                bool enablePlanar,
                float standardGlossiness,
                float standardMetallic,
                OverlayMode overlay,
                Color overlayTint,
                float overlayAlpha,
                string notes)
            {
                VenueId = venueId;
                Kind = kind;
                Roughness = roughness;
                SpecStrength = specStrength;
                SpecPower = specPower;
                ReflMultiplier = reflMultiplier;
                PlanarStrength = planarStrength;
                EnablePlanar = enablePlanar;
                StandardGlossiness = standardGlossiness;
                StandardMetallic = standardMetallic;
                Overlay = overlay;
                OverlayTint = overlayTint;
                OverlayAlpha = overlayAlpha;
                Notes = notes;
            }
        }

        /// <summary>
        /// Four inbox looks + cheap defaults for the other three flagships.
        /// Non-flagship courts are never retuned (rule 0.5 / Wave-6 scope).
        /// </summary>
        public static readonly GlossEntry[] FlagshipGloss =
        {
            // NBA indoor — high-gloss waxed maple (Web STRENGTH≈0.62 HDRI)
            new GlossEntry(
                "indoor", VenuePresetKind.Indoor,
                // After Filmic Linear-safe path: warm maple sheen closer to Web left panel.
                // Before crush-era: rough 0.52/spec 0.18/planar 0.12.
                roughness: 0.46f, specStrength: 0.24f, specPower: 18f, reflMultiplier: 0.44f,
                planarStrength: 0.18f, enablePlanar: true,
                standardGlossiness: 0.38f, standardMetallic: 0.02f,
                overlay: OverlayMode.None,
                overlayTint: new Color(1f, 0.96f, 0.88f, 1f), overlayAlpha: 0f,
                notes: "Linear maple post-filmic: planar 0.18 warm sheen, not black mirror"),

            // theater90s — warm aged wood (Web theater clamp 0.45, rougher clearcoat)
            new GlossEntry(
                "theater90s", VenuePresetKind.Theater90s,
                // After Filmic Linear-safe path: aged wood keeps warm toe, mild planar.
                roughness: 0.62f, specStrength: 0.18f, specPower: 16f, reflMultiplier: 0.36f,
                planarStrength: 0.16f, enablePlanar: true,
                standardGlossiness: 0.32f, standardMetallic: 0.01f,
                overlay: OverlayMode.None,
                overlayTint: new Color(1f, 0.90f, 0.78f, 1f), overlayAlpha: 0f,
                notes: "Linear aged wood post-filmic: planar 0.16 warm sheen"),

            // flowerCourt after rain — water-film mirror (NO planar RT; compose with GRK-12 puddles)
            new GlossEntry(
                "flowerCourt", VenuePresetKind.FlowerCourt,
                roughness: 0.18f, specStrength: 0.55f, specPower: 40f, reflMultiplier: 0f,
                planarStrength: 0f, enablePlanar: false,
                standardGlossiness: 0.82f, standardMetallic: 0.04f,
                overlay: OverlayMode.WetFilm,
                overlayTint: new Color(0.70f, 0.86f, 0.96f, 1f), overlayAlpha: 0.48f,
                notes: "Rain wet-film sheen via cheap overlay + MPB; Wet from GRK-01; puddles stay GRK-12"),

            // christmasEve — frost micro-glow
            new GlossEntry(
                "christmasEve", VenuePresetKind.ChristmasEve,
                roughness: 0.40f, specStrength: 0.42f, specPower: 30f, reflMultiplier: 0f,
                planarStrength: 0f, enablePlanar: false,
                standardGlossiness: 0.48f, standardMetallic: 0.03f,
                overlay: OverlayMode.FrostSheen,
                overlayTint: new Color(0.88f, 0.94f, 1.00f, 1f), overlayAlpha: 0.36f,
                notes: "Frost micro-glow: cool sheen overlay + mild Standard gloss on snow court"),

            // Cheap extras for remaining flagships (still exclusive; not the inbox four)
            new GlossEntry(
                "rainforest", VenuePresetKind.Rainforest,
                roughness: 0.58f, specStrength: 0.24f, specPower: 18f, reflMultiplier: 0f,
                planarStrength: 0f, enablePlanar: false,
                standardGlossiness: 0.30f, standardMetallic: 0.01f,
                overlay: OverlayMode.SoftSpec,
                overlayTint: new Color(0.55f, 0.62f, 0.48f, 1f), overlayAlpha: 0.10f,
                notes: "Damp canopy wood: soft low-budget sheen only"),

            new GlossEntry(
                "lunarCrater", VenuePresetKind.LunarCrater,
                roughness: 0.78f, specStrength: 0.08f, specPower: 12f, reflMultiplier: 0f,
                planarStrength: 0f, enablePlanar: false,
                standardGlossiness: 0.08f, standardMetallic: 0.00f,
                overlay: OverlayMode.None,
                overlayTint: Color.white, overlayAlpha: 0f,
                notes: "Dusty regolith matte — suppress gloss"),

            new GlossEntry(
                "walkingCastle", VenuePresetKind.WalkingCastle,
                roughness: 0.62f, specStrength: 0.20f, specPower: 16f, reflMultiplier: 0f,
                planarStrength: 0f, enablePlanar: false,
                standardGlossiness: 0.22f, standardMetallic: 0.01f,
                overlay: OverlayMode.SoftSpec,
                overlayTint: new Color(0.90f, 0.88f, 0.82f, 1f), overlayAlpha: 0.08f,
                notes: "Weathered castle timber: faint dry sheen"),
        };

        private static readonly int IdRoughness = Shader.PropertyToID("_Roughness");
        private static readonly int IdSpecStrength = Shader.PropertyToID("_SpecStrength");
        private static readonly int IdSpecPower = Shader.PropertyToID("_SpecPower");
        private static readonly int IdReflMultiplier = Shader.PropertyToID("_ReflMultiplier");
        private static readonly int IdGlossiness = Shader.PropertyToID("_Glossiness");
        private static readonly int IdMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int IdColor = Shader.PropertyToID("_Color");
        private static readonly int IdGlobalReflStrength = Shader.PropertyToID("_AiBAFloorReflStrength");

        private VenuePresetManager manager;
        private VenuePresetKind lastApplied = (VenuePresetKind)(-1);
        private bool forceReapply;
        private MaterialPropertyBlock block;
        private readonly List<Renderer> floorRenderers = new List<Renderer>(64);
        private GameObject overlayQuad;
        private Material overlayMat;
        private float forcedWet = -1f;
        private GlossEntry lastEntry;
        private bool hasLastEntry;

        private MaterialPropertyBlock Block => block ??= new MaterialPropertyBlock();

        public VenuePresetKind LastAppliedVenue => lastApplied;
        public int ApplyCount { get; private set; }
        public int BoundFloorCount => floorRenderers.Count;
        public bool HasLastEntry => hasLastEntry;
        public GlossEntry LastEntry => lastEntry;
        public float LastWetAmount { get; private set; }
        public bool OverlayActive => overlayQuad != null && overlayQuad.activeSelf;
        public string LastNotes { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<FlagshipFloorGlossPreset>() != null) return;
            var host = new GameObject("FlagshipFloorGlossPreset");
            DontDestroyOnLoad(host);
            host.AddComponent<FlagshipFloorGlossPreset>();
        }

        private void OnEnable()
        {
            ResolveManager();
            forceReapply = true;
        }

        private void OnDisable()
        {
            SetOverlayVisible(false, 0f, Color.white);
        }

        private void OnDestroy()
        {
            DestroyOverlay();
        }

        private void LateUpdate()
        {
            ResolveManager();
            bool frozen = IsGameplayFrozen(); // GRK-22 / PIT-02
            if (manager == null)
            {
                if (!frozen && forceReapply && TryGet(lastApplied, out _))
                {
                    forceReapply = false;
                    ApplyNow(lastApplied, quiet: false);
                }
                return;
            }

            VenuePresetKind active = manager.ActiveVenue;
            if (active != lastApplied || forceReapply)
            {
                forceReapply = false;
                ApplyNow(active, quiet: false);
                return;
            }

            // Pause: skip per-frame wet/overlay reassert so sheen does not keep evolving.
            if (frozen) return;

            if (TryGet(active, out var entry))
            {
                // Re-assert MPB + wet-reactive overlay (GRK-01 weather evolves).
                ApplyEntry(entry, quiet: true);
            }
        }

        public void RequestReapply()
        {
            forceReapply = true;
        }

        /// <summary>Verifier override: &lt;0 clears override and resumes reading GRK-01 Wet.</summary>
        public void ForceWetAmount(float wet01)
        {
            forcedWet = wet01;
            forceReapply = true;
        }

        public bool ApplyNow(VenuePresetKind kind, bool quiet = false)
        {
            RescanFloorRenderers();
            lastApplied = kind;
            if (!TryGet(kind, out var entry))
            {
                ClearFloorBlocks();
                ConfigurePlanar(null);
                SetOverlayVisible(false, 0f, Color.white);
                hasLastEntry = false;
                LastNotes = "skip non-flagship / no gloss retune";
                if (!quiet)
                    Debug.Log($"[GRK-18] skip non-target venue {kind} floors={floorRenderers.Count}");
                return false;
            }

            return ApplyEntry(entry, quiet);
        }

        public bool ForceApplyForVerify(VenuePresetKind kind, IEnumerable<Renderer> renderers, bool quiet = false)
        {
            floorRenderers.Clear();
            if (renderers != null)
            {
                foreach (var r in renderers)
                {
                    if (r != null && !floorRenderers.Contains(r))
                        floorRenderers.Add(r);
                }
            }
            if (floorRenderers.Count == 0)
                RescanFloorRenderers();
            return ApplyNow(kind, quiet);
        }

        public static bool TryGet(VenuePresetKind kind, out GlossEntry entry)
        {
            for (int i = 0; i < FlagshipGloss.Length; i++)
            {
                if (FlagshipGloss[i].Kind == kind)
                {
                    entry = FlagshipGloss[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static bool IsGlossTarget(VenuePresetKind kind) => TryGet(kind, out _);

        private bool ApplyEntry(in GlossEntry entry, bool quiet)
        {
            lastEntry = entry;
            hasLastEntry = true;
            LastNotes = entry.Notes;

            float wet = SampleWet01();
            LastWetAmount = wet;

            PushFloorProperties(entry, wet);
            ConfigurePlanar(entry);
            ConfigureOverlay(entry, wet);

            ApplyCount++;
            if (!quiet)
            {
                Debug.Log(
                    $"[GRK-18] gloss {entry.VenueId} floors={floorRenderers.Count} " +
                    $"rough={entry.Roughness:F2} spec={entry.SpecStrength:F2} planar={(entry.EnablePlanar ? entry.PlanarStrength : 0f):F2} " +
                    $"wet={wet:F2} overlay={entry.Overlay} — {entry.Notes}");
            }
            return true;
        }

        private void PushFloorProperties(in GlossEntry entry, float wet)
        {
            float rough = entry.Roughness;
            float spec = entry.SpecStrength;
            float power = entry.SpecPower;
            float reflMult = entry.ReflMultiplier;
            float gloss = entry.StandardGlossiness;
            float metal = entry.StandardMetallic;

            if (entry.Kind == VenuePresetKind.FlowerCourt)
            {
                // Dry meadow stays matte; rain lifts film mirror (still no planar RT).
                float w = Mathf.SmoothStep(0.05f, 0.72f, wet);
                rough = Mathf.Lerp(0.55f, entry.Roughness, w);
                spec = Mathf.Lerp(0.12f, entry.SpecStrength, w);
                gloss = Mathf.Lerp(0.16f, entry.StandardGlossiness, w);
                metal = Mathf.Lerp(0.0f, entry.StandardMetallic, w);
                reflMult = 0f;
            }
            else if (entry.Kind == VenuePresetKind.ChristmasEve)
            {
                // Mild frost pulse — keep budget tiny; freeze while paused/menu (PIT-02).
                float pulse = 1f;
                if (!IsGameplayFrozen())
                    pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 0.7f);
                gloss = entry.StandardGlossiness * pulse;
                spec = entry.SpecStrength * pulse;
            }

            var mpb = Block;
            for (int i = 0; i < floorRenderers.Count; i++)
            {
                var r = floorRenderers[i];
                if (r == null) continue;
                mpb.Clear();
                r.GetPropertyBlock(mpb);

                bool wrote = false;
                var mats = r.sharedMaterials;
                bool reflective = false;
                if (mats != null)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (mat != null && mat.shader != null &&
                            mat.shader.name.IndexOf("CourtReflective", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            reflective = true;
                            break;
                        }
                    }
                }

                if (reflective || RendererNameLooksLikeCourtFloor(r.gameObject.name))
                {
                    // CourtReflective path (indoor/theater A+ courtFloor)
                    mpb.SetFloat(IdRoughness, rough);
                    mpb.SetFloat(IdSpecStrength, spec);
                    mpb.SetFloat(IdSpecPower, power);
                    mpb.SetFloat(IdReflMultiplier, reflMult);
                    wrote = true;
                }

                // Standard / outdoor mats — only touch gloss props via MPB (never serialize mats).
                mpb.SetFloat(IdGlossiness, gloss);
                mpb.SetFloat(IdMetallic, metal);
                wrote = true;

                if (wrote)
                    r.SetPropertyBlock(mpb);
            }
        }

        private void ConfigurePlanar(GlossEntry? maybe)
        {
            Camera cam = Camera.main ?? FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Shader.SetGlobalFloat(IdGlobalReflStrength, 0f);
                return;
            }

            var planar = cam.GetComponent<AiBAPlanarFloorReflection>();
            if (maybe == null || !maybe.Value.EnablePlanar || maybe.Value.PlanarStrength <= 0.001f)
            {
                if (planar != null)
                {
                    planar.activeForCurrentVenue = false;
                    planar.reflectionStrength = 0f;
                }
                // Do not stomp global to 0 if another indoor system owns it and we're just skipping —
                // but for non-planar venues Web also zeros strength.
                if (maybe == null || (maybe.Value.Kind != VenuePresetKind.Indoor && maybe.Value.Kind != VenuePresetKind.Theater90s))
                    Shader.SetGlobalFloat(IdGlobalReflStrength, 0f);
                return;
            }

            var e = maybe.Value;
            if (planar == null)
                planar = cam.gameObject.AddComponent<AiBAPlanarFloorReflection>();
            planar.activeForCurrentVenue = true;
            planar.reflectionStrength = Mathf.Clamp(e.PlanarStrength, 0f, 0.8f);
            planar.courtY = 0.015f;
            Shader.SetGlobalFloat(IdGlobalReflStrength, planar.reflectionStrength);

            // Legacy overlay planar on IndoorArenaAtmosphere — keep strengths in sync, no second RT authored here.
            var legacy = FindFirstObjectByType<PlanarFloorReflection>();
            if (legacy != null)
                legacy.SetEnabled(true, planar.reflectionStrength);
        }

        private void ConfigureOverlay(in GlossEntry entry, float wet)
        {
            if (entry.Overlay == OverlayMode.None)
            {
                SetOverlayVisible(false, 0f, entry.OverlayTint);
                return;
            }

            float alpha = entry.OverlayAlpha;
            if (entry.Overlay == OverlayMode.WetFilm)
                alpha *= Mathf.SmoothStep(0.05f, 0.75f, wet);
            else if (entry.Overlay == OverlayMode.FrostSheen)
                alpha *= IsGameplayFrozen() ? 1f : (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 0.55f));
            else if (entry.Overlay == OverlayMode.SoftSpec)
                alpha *= 0.9f;

            if (alpha < 0.01f)
            {
                SetOverlayVisible(false, 0f, entry.OverlayTint);
                return;
            }

            EnsureOverlay();
            SetOverlayVisible(true, alpha, entry.OverlayTint);
        }

        private float SampleWet01()
        {
            if (forcedWet >= 0f)
                return Mathf.Clamp01(forcedWet);

            var weather = FindFirstObjectByType<TianshanWeatherController>();
            if (weather != null)
                return Mathf.Clamp01(weather.Wet);

            var puddle = FindFirstObjectByType<TianshanPuddleAndAlpenglowFx>();
            if (puddle != null)
                return Mathf.Clamp01(puddle.WetRead);

            // No weather in scene: flowerCourt verify can ForceWetAmount; live dry default.
            return 0f;
        }

        private void RescanFloorRenderers()
        {
            floorRenderers.Clear();
            var all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer) continue;
                if (!IsFloorCandidate(r)) continue;
                floorRenderers.Add(r);
            }
        }

        private static bool IsFloorCandidate(Renderer r)
        {
            string n = r.gameObject.name;
            if (RendererNameLooksLikeCourtFloor(n)) return true;

            var mats = r.sharedMaterials;
            if (mats == null) return false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader == null) continue;
                if (m.shader.name.IndexOf("CourtReflective", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            // Horizontal near-ground mesh (outdoor turf / snow court) — cheap heuristic, no mat edits.
            if (r is MeshRenderer || r is SkinnedMeshRenderer)
            {
                var b = r.bounds;
                if (b.size.y < 0.55f && b.center.y < 0.65f && b.size.x * b.size.z > 8f)
                {
                    if (n.IndexOf("court", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("snowCourt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Turf", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("RoofCourt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Maple", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Apron", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static bool RendererNameLooksLikeCourtFloor(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n.IndexOf("courtFloor", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("MapleCourtFloor", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("GymApronFloor", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("arenaSubFloor", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("ThinSnowCourt", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("RoofCourt", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("courtZone", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("courtLine", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || n.IndexOf("courtMark", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ClearFloorBlocks()
        {
            for (int i = 0; i < floorRenderers.Count; i++)
            {
                var r = floorRenderers[i];
                if (r != null) r.SetPropertyBlock(null);
            }
        }

        private void EnsureOverlay()
        {
            if (overlayQuad != null && overlayMat != null) return;

            DestroyOverlay();

            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAFlagshipFloorGlossOverlay")
                        ?? Shader.Find("AiBA/FlagshipFloorGlossOverlay")
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Unlit/Transparent")
                        ?? Shader.Find("Unlit/Color");
            if (sh == null) return;

            overlayMat = new Material(sh) { name = "GRK18_FloorGlossOverlay", hideFlags = HideFlags.HideAndDontSave };
            if (overlayMat.HasProperty("_Color"))
                overlayMat.SetColor("_Color", new Color(1f, 1f, 1f, 0.2f));

            overlayQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            overlayQuad.name = "GRK18_FlagshipFloorGlossOverlay";
            overlayQuad.hideFlags = HideFlags.DontSave;
            // Play-mode DDOL only — editor/batch verifiers cannot call DontDestroyOnLoad.
            if (Application.isPlaying)
                Object.DontDestroyOnLoad(overlayQuad);
            else
                overlayQuad.transform.SetParent(transform, true);
            var col = overlayQuad.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            // Court plane — slightly above y=0 so it composites over turf / maple without z-fight.
            overlayQuad.transform.position = new Vector3(0f, 0.028f, TrainingGymConfig.CourtCenterZ);
            overlayQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            overlayQuad.transform.localScale = new Vector3(
                TrainingGymConfig.CourtWidth * 0.92f,
                TrainingGymConfig.CourtLength * 0.92f,
                1f);

            var mr = overlayQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = overlayMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            overlayQuad.SetActive(false);
        }

        private void SetOverlayVisible(bool on, float alpha, Color tint)
        {
            if (!on)
            {
                if (overlayQuad != null) overlayQuad.SetActive(false);
                return;
            }

            EnsureOverlay();
            if (overlayQuad == null || overlayMat == null) return;

            Color c = tint;
            c.a = Mathf.Clamp01(alpha);
            if (overlayMat.HasProperty("_Color")) overlayMat.SetColor("_Color", c);
            else if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", c);
            overlayMat.color = c;
            overlayQuad.SetActive(true);
            // Keep centered on court each assert (venues may move shell).
            overlayQuad.transform.position = new Vector3(0f, 0.028f, TrainingGymConfig.CourtCenterZ);
        }

        private void DestroyOverlay()
        {
            if (overlayMat != null)
            {
                if (Application.isPlaying) Destroy(overlayMat);
                else DestroyImmediate(overlayMat);
                overlayMat = null;
            }
            if (overlayQuad != null)
            {
                if (Application.isPlaying) Destroy(overlayQuad);
                else DestroyImmediate(overlayQuad);
                overlayQuad = null;
            }
        }


        private static bool IsGameplayFrozen() => GrkVenueFxLifecycle.IsGameplayFrozenInScene();

        private void ResolveManager()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
        }
    }
}
