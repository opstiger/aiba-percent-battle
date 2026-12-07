using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-26 · Exclusive walkingCastle chimney soot/steam volumetric layers + deck
    /// wind-blown flag ribbons + riveted boiler armor highlight overlay.
    /// Composes with AGY-S7 <see cref="WalkingCastleAtmosphereController"/> —
    /// does NOT rewrite that file, does NOT dual-mount a second atmosphere controller (PIT-04).
    /// Existing controller keeps: cloud drift, leg gait, chimney transform puff, pennant
    /// rotation flutter, chain-net sway. This overlay only adds particle volume + extra
    /// soft cloth ribbons + MaterialPropertyBlock rivet sheen.
    /// Web baseline: 71d3509 / v2.49.16 walking-castle.js chimneyPlumes / flagsAndSteam / steamValves.
    /// Auto-mount RuntimeInitialize; activate only on walkingCastle; pause via
    /// IsGameplayPaused || IsInMenu (PIT-02); leave via GrkVenueFxLifecycle.HideRoot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WalkingCastleSmokeFlagOverlay : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16 walking-castle.js chimneyPlumes+flagsAndSteam+steamValves";
        public const string OverlayRootName = "GRK26_CastleSmokeFlagRoot";
        public const string TargetVenueId = "walkingCastle";

        // Approximate flue mouths from walking-castle.js makeHull smoke[] (x,y,z) with Unity X-flip
        // matching VenuePresetManager sun X-negation convention. Used only when APlus names missing.
        private static readonly Vector3[] FallbackFlueMouths =
        {
            new Vector3(-16.9f, 9.1f, 20.8f),
            new Vector3(-23.2f, 10.6f, 24.7f),
            new Vector3(-8.8f, 5.4f, 28.2f),
            new Vector3(17.6f, 5.7f, 18.9f),
            new Vector3(13.0f, 4.5f, 22.3f),
            new Vector3(-15.2f, 1.4f, -10.1f)
        };

        private static readonly Vector3[] FallbackFlagMounts =
        {
            new Vector3(18.0f, 2.7f, -13.3f),
            new Vector3(16.7f, 7.7f, -4.2f),
            new Vector3(-16.0f, 9.9f, 4.2f)
        };

        private static readonly Color32 SootDark = new Color32(18, 20, 24, 160);
        private static readonly Color32 SootMid = new Color32(52, 56, 62, 110);
        private static readonly Color32 SteamLite = new Color32(210, 218, 226, 95);
        private static readonly Color32 SteamWhite = new Color32(246, 248, 251, 70);
        private static readonly Color32 ValveWhite = new Color32(240, 244, 250, 120);

        private VenuePresetManager venueManager;
        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceActive;
        private bool forceRebuild;
        private bool built;
        private bool lastPaused;
        private float clock;
        private float rivetPulse;

        private GameObject overlayRoot;
        private readonly List<ParticleSystem> sootStacks = new List<ParticleSystem>(8);
        private readonly List<ParticleSystem> steamStacks = new List<ParticleSystem>(8);
        private readonly List<ParticleSystem> valvePuffs = new List<ParticleSystem>(8);
        private readonly List<Transform> flagRibbons = new List<Transform>(16);
        private readonly List<float> flagPhases = new List<float>(16);
        private readonly List<Quaternion> flagRestLocal = new List<Quaternion>(16);
        private readonly List<Vector3> flagBaseScale = new List<Vector3>(16);
        private readonly List<Renderer> rivetRenderers = new List<Renderer>(24);
        private readonly List<Material> ownedMats = new List<Material>(16);
        private MaterialPropertyBlock rivetBlock;
        private WalkingCastleAtmosphereController observedAtmosphere;
        private int boundFlueCount;
        private int boundFlagCount;
        private int boundRivetCount;
        private int atmosphereWindClothObserved = -1;
        private int atmosphereSteamPlumeObserved = -1;

        public bool IsBuilt => built;
        public bool IsActiveForCastle => built && overlayRoot != null && overlayRoot.activeSelf;
        public bool IsPaused => lastPaused;
        public int SootEmitterCount => sootStacks.Count;
        public int SteamEmitterCount => steamStacks.Count;
        public int ValveEmitterCount => valvePuffs.Count;
        public int FlagRibbonCount => flagRibbons.Count;
        public int RivetRendererCount => boundRivetCount;
        public int BoundFlueCount => boundFlueCount;
        public int AtmosphereWindClothObserved => atmosphereWindClothObserved;
        public int AtmosphereSteamPlumeObserved => atmosphereSteamPlumeObserved;
        public GameObject FxRoot => overlayRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(overlayRoot);
        public float Clock => clock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<WalkingCastleSmokeFlagOverlay>() != null) return;
            var host = new GameObject("WalkingCastleSmokeFlagOverlay");
            DontDestroyOnLoad(host);
            host.AddComponent<WalkingCastleSmokeFlagOverlay>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
        }

        private void OnDestroy()
        {
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            if (forceActive)
            {
                SyncPause();
                if (!lastPaused) StepLive(Time.deltaTime);
                return;
            }

            ResolveRefs();
            VenuePresetKind active = venueManager != null ? venueManager.ActiveVenue : lastVenue;
            bool want = active == VenuePresetKind.WalkingCastle;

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
            StepLive(Time.deltaTime);
        }

        public void ForceActivateForVerify(Transform castleRoot = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.WalkingCastle;
            EnsureBuiltAndShow(castleRoot);
            SetPaused(false);
            ObserveAtmosphere(castleRoot);
        }

        public void ForceDeactivateForVerify()
        {
            forceActive = false;
            Hide();
        }

        public void ResetOnSwitch()
        {
            clock = 0f;
            rivetPulse = 0f;
            RestoreFlagRests();
            ClearRivetMpb();
            GrkVenueFxLifecycle.StopAndClearParticlesUnder(overlayRoot);
            if (overlayRoot != null && IsActiveForCastle)
            {
                for (int i = 0; i < sootStacks.Count; i++)
                    if (sootStacks[i] != null) sootStacks[i].Play(true);
                for (int i = 0; i < steamStacks.Count; i++)
                    if (steamStacks[i] != null) steamStacks[i].Play(true);
                for (int i = 0; i < valvePuffs.Count; i++)
                    if (valvePuffs[i] != null) valvePuffs[i].Play(true);
            }
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            for (int i = 0; i < sootStacks.Count; i++)
                GrkVenueFxLifecycle.GateParticleSimulation(sootStacks[i], !paused);
            for (int i = 0; i < steamStacks.Count; i++)
                GrkVenueFxLifecycle.GateParticleSimulation(steamStacks[i], !paused);
            for (int i = 0; i < valvePuffs.Count; i++)
                GrkVenueFxLifecycle.GateParticleSimulation(valvePuffs[i], !paused);
        }

        /// <summary>Editor capture pump: advance particles + flag flutter without depending on playmode delta.</summary>
        public void EditorCapturePump(float dt)
        {
            float step = Mathf.Max(0f, dt);
            if (!lastPaused)
            {
                clock += step;
                StepFlags(step);
                StepRivets(step);
                StepValveBurst(step);
            }
            for (int i = 0; i < sootStacks.Count; i++)
                if (sootStacks[i] != null) sootStacks[i].Simulate(step, true, false, true);
            for (int i = 0; i < steamStacks.Count; i++)
                if (steamStacks[i] != null) steamStacks[i].Simulate(step, true, false, true);
            for (int i = 0; i < valvePuffs.Count; i++)
                if (valvePuffs[i] != null) valvePuffs[i].Simulate(step, true, false, true);
        }

        public void WarmParticles(float seconds = 4.5f)
        {
            float t = Mathf.Clamp(seconds, 0.5f, 12f);
            float slice = 0.08f;
            int n = Mathf.CeilToInt(t / slice);
            for (int i = 0; i < n; i++)
                EditorCapturePump(slice);
        }

        private void StepLive(float dt)
        {
            float step = Mathf.Min(0.05f, Mathf.Max(0f, dt));
            clock += step;
            StepFlags(step);
            StepRivets(step);
            StepValveBurst(step);
        }

        private void EnsureBuiltAndShow(Transform castleRoot = null)
        {
            if (!built) BuildVisuals(castleRoot);
            else if (castleRoot != null && overlayRoot != null && overlayRoot.transform.parent != castleRoot)
                overlayRoot.transform.SetParent(castleRoot, true);
            if (overlayRoot != null) overlayRoot.SetActive(true);
            ObserveAtmosphere(castleRoot);
        }

        private void Hide()
        {
            RestoreFlagRests();
            ClearRivetMpb();
            GrkVenueFxLifecycle.HideRoot(overlayRoot);
        }

        private void ResolveRefs()
        {
            if (venueManager == null)
                venueManager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void SyncPause()
        {
            bool paused = liveDriver != null && (liveDriver.IsGameplayPaused || liveDriver.IsInMenu);
            if (paused != lastPaused) SetPaused(paused);
        }

        private void ObserveAtmosphere(Transform castleRoot)
        {
            observedAtmosphere = null;
            if (castleRoot != null)
                observedAtmosphere = castleRoot.GetComponentInChildren<WalkingCastleAtmosphereController>(true);
            if (observedAtmosphere == null)
                observedAtmosphere = FindFirstObjectByType<WalkingCastleAtmosphereController>();
            if (observedAtmosphere != null)
            {
                atmosphereWindClothObserved = observedAtmosphere.WindClothCount;
                atmosphereSteamPlumeObserved = observedAtmosphere.SteamPlumeCount;
            }
        }

        private void BuildVisuals(Transform castleRoot)
        {
            TeardownVisuals();

            Transform parent = castleRoot != null ? castleRoot : transform;
            overlayRoot = new GameObject(OverlayRootName);
            overlayRoot.transform.SetParent(parent, false);

            var flues = new List<Vector3>(8);
            var flags = new List<Vector3>(8);
            CollectNamedAnchors(parent, flues, flags);
            // Always seed Web stack mouths so chimney columns read as multi-stack volume
            // (APlus risingChimneyExhaust / rivetedUpperFlues often collapse to 1–2 bounds centers).
            for (int i = 0; i < FallbackFlueMouths.Length; i++)
                flues.Add(FallbackFlueMouths[i]);
            // APlus pennant meshes are often baked far below deck (local 0 with authored verts).
            // Prefer Web balcony mounts when named anchors look off-deck.
            bool flagsSane = false;
            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i].y > 0.5f && flags[i].y < 18f) { flagsSane = true; break; }
            }
            if (!flagsSane)
            {
                flags.Clear();
                for (int i = 0; i < FallbackFlagMounts.Length; i++)
                    flags.Add(FallbackFlagMounts[i]);
            }
            else if (flags.Count < 3)
            {
                for (int i = 0; i < FallbackFlagMounts.Length; i++)
                    flags.Add(FallbackFlagMounts[i]);
            }

            boundFlueCount = flues.Count;
            boundFlagCount = flags.Count;
            CollectRivetRenderers(parent);

            for (int i = 0; i < flues.Count; i++)
            {
                float coal = i < 3 ? 0.92f : (i < 5 ? 0.55f : 0.22f);
                sootStacks.Add(BuildSootPs($"ChimneySoot_{i}", overlayRoot.transform, flues[i], coal));
                steamStacks.Add(BuildSteamPs($"ChimneySteam_{i}", overlayRoot.transform, flues[i] + new Vector3(0.15f, 0.35f, 0.1f), coal));
            }

            // Side hull pressurized white steam valves (web steamValves) — stride-ish rhythm.
            Vector3[] valves =
            {
                new Vector3(-9.2f, 1.6f, -6.5f),
                new Vector3(9.4f, 1.8f, -4.8f),
                new Vector3(-8.6f, 2.1f, 8.2f),
                new Vector3(8.8f, 1.9f, 10.4f)
            };
            for (int i = 0; i < valves.Length; i++)
                valvePuffs.Add(BuildValvePs($"SteamValve_{i}", overlayRoot.transform, valves[i], i * 0.37f));

            BuildFlagRibbons(flags);
            built = true;
        }

        private void CollectNamedAnchors(Transform searchRoot, List<Vector3> flues, List<Vector3> flags)
        {
            if (searchRoot == null) return;
            var trs = searchRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < trs.Length; i++)
            {
                Transform t = trs[i];
                if (t == null) continue;
                string n = t.name;
                if (n.IndexOf("risingChimneyExhaust", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("rivetedUpperFlues", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Vector3 p = WorldAnchor(t);
                    // Prefer mouth-ish high points of flues / exhaust.
                    if (n.IndexOf("risingChimneyExhaust", StringComparison.OrdinalIgnoreCase) >= 0)
                        p += Vector3.up * 0.4f;
                    flues.Add(p);
                }
                else if (n.IndexOf("windPennant", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("balconyFlagSocket", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("castleOuterPennants", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flags.Add(WorldAnchor(t));
                }
            }
        }

        private static Vector3 WorldAnchor(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            if (r != null) return r.bounds.center;
            return t.position;
        }

        private void CollectRivetRenderers(Transform searchRoot)
        {
            rivetRenderers.Clear();
            boundRivetCount = 0;
            if (searchRoot == null) return;
            var renders = searchRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renders.Length; i++)
            {
                var r = renders[i];
                if (r == null) continue;
                string n = r.name;
                if (n.IndexOf("rivetedBoilerArmor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("rivetedUpperFlues", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("rivetedSnoutShutter", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    rivetRenderers.Add(r);
                }
            }
            boundRivetCount = rivetRenderers.Count;
        }

        private void BuildFlagRibbons(List<Vector3> mounts)
        {
            flagRibbons.Clear();
            flagPhases.Clear();
            flagRestLocal.Clear();
            flagBaseScale.Clear();
            var clothMatA = MakeLit(new Color(0.58f, 0.41f, 0.35f), 0f, 0.18f);
            var clothMatB = MakeLit(new Color(0.45f, 0.48f, 0.47f), 0f, 0.16f);
            var clothMatC = MakeLit(new Color(0.67f, 0.59f, 0.43f), 0f, 0.16f);
            Material[] mats = { clothMatA, clothMatB, clothMatC };

            for (int i = 0; i < mounts.Count; i++)
            {
                // Soft secondary ribbons near each mount — NOT reparented onto atmosphere windCloth
                // transforms, so AGY pennant rotation stays sole owner of those meshes (PIT-04).
                for (int r = 0; r < 2; r++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    go.name = $"DeckWindRibbon_{i}_{r}";
                    DestroyCollider(go);
                    go.transform.SetParent(overlayRoot.transform, false);
                    Vector3 pos = mounts[i] + new Vector3(r * 0.35f - 0.1f, 0.55f + r * 0.12f, r * 0.08f);
                    go.transform.position = pos;
                    go.transform.localScale = new Vector3(1.55f + r * 0.25f, 0.62f + r * 0.08f, 1f);
                    go.transform.rotation = Quaternion.Euler(8f, -28f + i * 18f, 12f);
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mats[(i + r) % mats.Length];
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    flagRibbons.Add(go.transform);
                    flagPhases.Add(i * 1.73f + r * 0.91f);
                    flagRestLocal.Add(go.transform.localRotation);
                    flagBaseScale.Add(go.transform.localScale);
                }
            }

            // Extra torn-canvas flutter strips for deck edge density.
            for (int i = 0; i < 3; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"DeckTornRibbon_{i}";
                DestroyCollider(go);
                go.transform.SetParent(overlayRoot.transform, false);
                go.transform.position = new Vector3(-10.5f + i * 7.2f, 1.35f, -13.6f);
                go.transform.localScale = new Vector3(1.1f, 0.85f, 1f);
                go.transform.rotation = Quaternion.Euler(5f, 12f, -8f);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats[i % mats.Length];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                flagRibbons.Add(go.transform);
                flagPhases.Add(2.4f + i * 1.1f);
                flagRestLocal.Add(go.transform.localRotation);
                flagBaseScale.Add(go.transform.localScale);
            }
        }

        private void StepFlags(float dt)
        {
            // Gust harmonics inspired by walking-castle.js flagsAndSteam / hanging cloth billow.
            float t = clock;
            float gust = 0.90f + 0.28f * Mathf.Sin(t * 1.46f) + 0.19f * Mathf.Sin(t * 0.72f + 2.8f);
            for (int i = 0; i < flagRibbons.Count; i++)
            {
                Transform tr = flagRibbons[i];
                if (tr == null) continue;
                float phase = flagPhases[i];
                float flutter = Mathf.Sin(t * 5.4f + phase) * 10.5f * gust;
                float billow = Mathf.Sin(t * 2.3f + phase * 0.7f) * 6.2f * gust;
                Quaternion rest = i < flagRestLocal.Count ? flagRestLocal[i] : Quaternion.identity;
                tr.localRotation = rest * Quaternion.Euler(flutter * 0.55f, billow * 0.35f, flutter);
                Vector3 bscale = i < flagBaseScale.Count ? flagBaseScale[i] : Vector3.one;
                float sx = 1f + 0.07f * Mathf.Sin(t * 3.1f + phase);
                float sy = 1f + 0.10f * Mathf.Sin(t * 2.6f + phase + 1.2f);
                tr.localScale = new Vector3(bscale.x * sx, bscale.y * sy, bscale.z);
            }
        }

        private void StepRivets(float dt)
        {
            if (rivetRenderers.Count == 0) return;
            rivetPulse += dt;
            float pulse = 0.55f + 0.45f * Mathf.Sin(rivetPulse * 1.7f);
            rivetBlock ??= new MaterialPropertyBlock();
            Color emit = new Color(0.35f, 0.28f, 0.18f, 1f) * (0.08f + 0.10f * pulse);
            for (int i = 0; i < rivetRenderers.Count; i++)
            {
                var r = rivetRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(rivetBlock);
                if (r.sharedMaterial != null)
                {
                    if (r.sharedMaterial.HasProperty("_Metallic"))
                        rivetBlock.SetFloat("_Metallic", Mathf.Lerp(0.42f, 0.72f, pulse));
                    if (r.sharedMaterial.HasProperty("_Glossiness"))
                        rivetBlock.SetFloat("_Glossiness", Mathf.Lerp(0.38f, 0.72f, pulse));
                    if (r.sharedMaterial.HasProperty("_Smoothness"))
                        rivetBlock.SetFloat("_Smoothness", Mathf.Lerp(0.38f, 0.72f, pulse));
                    if (r.sharedMaterial.HasProperty("_EmissionColor"))
                        rivetBlock.SetColor("_EmissionColor", emit);
                }
                r.SetPropertyBlock(rivetBlock);
            }
        }

        private void StepValveBurst(float dt)
        {
            // Keep valves looping; occasional rate bump via emission already configured.
            // dt reserved for future stride-sync with atmosphere gait without owning gait.
            _ = dt;
        }

        private void RestoreFlagRests()
        {
            for (int i = 0; i < flagRibbons.Count; i++)
            {
                if (flagRibbons[i] == null) continue;
                if (i < flagRestLocal.Count)
                    flagRibbons[i].localRotation = flagRestLocal[i];
            }
        }

        private void ClearRivetMpb()
        {
            if (rivetBlock == null) return;
            for (int i = 0; i < rivetRenderers.Count; i++)
            {
                if (rivetRenderers[i] == null) continue;
                rivetRenderers[i].SetPropertyBlock(null);
            }
        }

        private ParticleSystem BuildSootPs(string name, Transform parent, Vector3 worldPos, float coal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.35f + coal * 0.75f, 3.6f + coal * 1.4f);
            // PIT-01: Color32
            Color32 sootA = Color32.Lerp(SootMid, SootDark, coal);
            Color32 sootB = Color32.Lerp(SootDark, new Color32(8, 9, 11, 90), coal);
            main.startColor = new ParticleSystem.MinMaxGradient(sootA, sootB);
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.12f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var emission = ps.emission;
            emission.rateOverTime = 11f + coal * 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f + coal * 6f;
            shape.radius = 0.22f + coal * 0.18f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            // PIT: all axes same MinMaxCurve mode (TwoConstants)
            vol.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.45f);
            vol.y = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            vol.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.85f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.12f, 0.13f, 0.15f), 0f),
                    new GradientColorKey(new Color(0.22f, 0.23f, 0.26f), 0.45f),
                    new GradientColorKey(new Color(0.30f, 0.31f, 0.33f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.05f, 0f),
                    new GradientAlphaKey(0.72f * Mathf.Lerp(0.75f, 1f, coal), 0.16f),
                    new GradientAlphaKey(0.22f, 0.7f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f + coal * 0.25f;
            noise.frequency = 0.28f;
            noise.scrollSpeed = 0.15f;
            noise.octaveCount = 2;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeParticleMat(new Color(0.14f, 0.15f, 0.17f, 0.55f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play(true);
            return ps;
        }

        private ParticleSystem BuildSteamPs(string name, Transform parent, Vector3 worldPos, float coal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 7.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 4.6f);
            // PIT-01 Color32 — lighter steam layer for volumetric puff
            main.startColor = new ParticleSystem.MinMaxGradient(SteamLite, SteamWhite);
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.18f;

            var emission = ps.emission;
            emission.rateOverTime = 8f + (1f - coal) * 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.28f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.55f);
            vol.y = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
            vol.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 2.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.82f, 0.85f, 0.88f), 0f),
                    new GradientColorKey(new Color(0.92f, 0.94f, 0.96f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0f),
                    new GradientAlphaKey(0.52f, 0.18f),
                    new GradientAlphaKey(0.12f, 0.75f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.12f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeParticleMat(new Color(0.90f, 0.93f, 0.96f, 0.35f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        private ParticleSystem BuildValvePs(string name, Transform parent, Vector3 worldPos, float phase)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(ValveWhite, SteamWhite); // PIT-01
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;

            var emission = ps.emission;
            // Intermittent pressurized puffs — low continuous + burst pulses (~gait family).
            emission.rateOverTime = 2.2f;
            emission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0.2f + phase * 0.15f, (short)8)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.08f;
            shape.rotation = new Vector3(0f, 35f + phase * 40f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.92f, 0.95f), 1f) },
                new[]
                {
                    new GradientAlphaKey(0.35f, 0f),
                    new GradientAlphaKey(0.22f, 0.35f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeParticleMat(new Color(0.95f, 0.97f, 1f, 0.4f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        private Texture2D softParticleTex;

        private Texture2D SoftParticleTex
        {
            get
            {
                if (softParticleTex != null) return softParticleTex;
                const int n = 64;
                softParticleTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "GRK26_SoftParticle",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color32[n * n];
                float c = (n - 1) * 0.5f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a); // smoothstep soft edge
                    byte b = (byte)(a * 255f);
                    pixels[y * n + x] = new Color32(255, 255, 255, b);
                }
                softParticleTex.SetPixels32(pixels);
                softParticleTex.Apply(false, true);
                return softParticleTex;
            }
        }

        private Material MakeParticleMat(Color tint)
        {
            var sh = Shader.Find("Particles/Standard Unlit")
                     ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                     ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "GRK26_Particle", color = tint };
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", SoftParticleTex);
            // Transparent alpha blend
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            ownedMats.Add(mat);
            return mat;
        }

        private Material MakeLit(Color albedo, float metallic, float gloss)
        {
            var sh = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(sh) { name = "GRK26_Cloth" };
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
            ownedMats.Add(mat);
            return mat;
        }

        private void TeardownVisuals()
        {
            ClearRivetMpb();
            sootStacks.Clear();
            steamStacks.Clear();
            valvePuffs.Clear();
            flagRibbons.Clear();
            flagPhases.Clear();
            flagRestLocal.Clear();
            flagBaseScale.Clear();
            rivetRenderers.Clear();
            boundFlueCount = 0;
            boundFlagCount = 0;
            boundRivetCount = 0;
            if (overlayRoot != null)
            {
                if (Application.isPlaying) Destroy(overlayRoot);
                else DestroyImmediate(overlayRoot);
                overlayRoot = null;
            }
            if (softParticleTex != null)
            {
                if (Application.isPlaying) Destroy(softParticleTex);
                else DestroyImmediate(softParticleTex);
                softParticleTex = null;
            }
            for (int i = 0; i < ownedMats.Count; i++)
            {
                if (ownedMats[i] == null) continue;
                if (Application.isPlaying) Destroy(ownedMats[i]);
                else DestroyImmediate(ownedMats[i]);
            }
            ownedMats.Clear();
            built = false;
        }

        private static void DestroyCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }
}
