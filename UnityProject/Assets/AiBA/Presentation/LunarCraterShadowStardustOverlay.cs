using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-28 · Exclusive lunarCrater hard-shadow / stardust / Earth blue-halo overlay.
    /// Composes with GRK-09 <see cref="LunarCraterWonderController"/> — does NOT rewrite that
    /// file, does NOT dual-mount a second hare / Earth / eclipse driver (PIT-04 / F5).
    /// Web baseline: 71d3509 / v2.49.16 environments.js lunarCrater vacuum lighting
    /// (ambient≈0.08, sun≈2.02, shadow.radius≈0.8) + world-wonders.js lunarStars / Earth halo.
    /// Auto-mount RuntimeInitialize; lunarCrater only; pause via IsGameplayPaused || IsInMenu;
    /// leave via GrkVenueFxLifecycle.HideRoot + restore prior lighting.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LunarCraterShadowStardustOverlay : MonoBehaviour
    {
        public const string WebBaseline =
            "71d3509 / v2.49.16 environments.js lunarCrater vacuum + world-wonders.js lunarStars / Earth halo";
        public const string OverlayRootName = "GRK28_ShadowStardustRoot";
        public const string TargetVenueId = "lunarCrater";
        public const string EarthriseObjectName = "GRK09_LunarEarthrise";

        private static readonly Color32 StarCore = new Color32(230, 236, 255, 210);
        private static readonly Color32 StarBlue = new Color32(150, 190, 255, 160);
        private static readonly Color32 HaloBlue = new Color32(90, 150, 255, 90);
        private static readonly Color32 HaloCyan = new Color32(120, 190, 255, 55);
        private static readonly Color Regolith = new Color(0.52f, 0.53f, 0.55f, 1f);
        private static readonly Color RockShade = new Color(0.28f, 0.29f, 0.31f, 1f);

        // Rim rocks that cast knife-edge vacuum shadows — sideline / far rim, not hoop corridor.
        private static readonly Vector3[] CraterRimAnchors =
        {
            new Vector3(-6.8f, 0.0f, -3.2f),
            new Vector3(-7.6f, 0.0f, 1.4f),
            new Vector3(7.2f, 0.0f, -4.0f),
            new Vector3(6.9f, 0.0f, 2.1f),
            new Vector3(-5.4f, 0.0f, -11.8f),
            new Vector3(5.8f, 0.0f, -12.4f),
        };

        private VenuePresetManager venueManager;
        private TrainingGymRackRushDriver liveDriver;
        private LunarCraterWonderController observedWonder;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceActive;
        private bool forceRebuild;
        private bool built;
        private bool lastPaused;
        private bool lightingApplied;
        private float clock;

        private GameObject overlayRoot;
        private ParticleSystem stardust;
        private MeshRenderer earthHaloOuter;
        private MeshRenderer earthHaloInner;
        private Transform boundEarth;
        private readonly List<MeshRenderer> craterRocks = new List<MeshRenderer>(12);
        private readonly List<Material> ownedMats = new List<Material>(16);
        private MaterialPropertyBlock earthBlock;
        private MaterialPropertyBlock haloBlock;

        // Lighting restore snapshots (other venues must not inherit lunar knife-edge).
        private bool hadAmbientSnapshot;
        private Color prevAmbientLight;
        private AmbientMode prevAmbientMode;
        private bool prevFog;
        private Color prevFogColor;
        private float prevFogDensity;
        private FogMode prevFogMode;
        private Light boundKeyLight;
        private bool hadKeySnapshot;
        private LightShadows prevKeyShadows;
        private float prevKeyShadowStrength;
        private float prevKeyIntensity;
        private Color prevKeyColor;
        private LightType prevKeyType;
        private Quaternion prevKeyRotation;
        private float prevHaloTight = 8.5f;
        private float prevHaloGain = 1f;
        private bool earthPropsTouched;

        private int craterRockCount;
        private int stardustEmitterCount;
        private int earthHaloShellCount;
        private bool wonderEarthObserved;
        private bool wonderHareObserved;

        public bool IsBuilt => built;
        public bool IsActiveForLunar => built && overlayRoot != null && overlayRoot.activeSelf;
        public bool IsPaused => lastPaused;
        public int CraterRockCount => craterRockCount;
        public int StardustEmitterCount => stardustEmitterCount;
        public int EarthHaloShellCount => earthHaloShellCount;
        public bool WonderEarthObserved => wonderEarthObserved;
        public bool WonderHareObserved => wonderHareObserved;
        public bool LightingKnifeEdgeApplied => lightingApplied;
        public GameObject FxRoot => overlayRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(overlayRoot);
        public float Clock => clock;
        public Vector3 PrimaryRockWorld =>
            craterRockCount > 0 && craterRocks.Count > 0 && craterRocks[0] != null
                ? craterRocks[0].transform.position
                : CraterRimAnchors[0] + Vector3.up * 0.55f;
        public Vector3 EarthHaloWorld =>
            earthHaloOuter != null ? earthHaloOuter.transform.position : ResolveEarthWorld();
        public Vector3 StardustWorld =>
            stardust != null ? stardust.transform.position : new Vector3(0f, 18f, -6f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<LunarCraterShadowStardustOverlay>() != null) return;
            var host = new GameObject("LunarCraterShadowStardustOverlay");
            DontDestroyOnLoad(host);
            host.AddComponent<LunarCraterShadowStardustOverlay>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
        }

        private void OnDestroy()
        {
            RestoreLighting();
            RestoreEarthProps();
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
            bool want = active == VenuePresetKind.LunarCrater;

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

        public void ForceActivateForVerify(Transform parent = null)
        {
            forceActive = true;
            lastVenue = VenuePresetKind.LunarCrater;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
            ObserveWonder();
        }

        public void ForceDeactivateForVerify()
        {
            forceActive = false;
            Hide();
        }

        public void ResetOnSwitch()
        {
            clock = 0f;
            GrkVenueFxLifecycle.StopAndClearParticlesUnder(overlayRoot);
            if (overlayRoot != null && IsActiveForLunar && stardust != null)
                stardust.Play(true);
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            GrkVenueFxLifecycle.GateParticleSimulation(stardust, !paused);
        }

        public void EditorCapturePump(float dt)
        {
            float step = Mathf.Max(0f, dt);
            if (!lastPaused)
            {
                clock += step;
                StepHaloBreath(step);
                TrackEarth();
            }
            if (stardust != null) stardust.Simulate(step, true, false, true);
        }

        public void WarmParticles(float seconds)
        {
            float left = Mathf.Max(0f, seconds);
            while (left > 0f)
            {
                float step = Mathf.Min(0.05f, left);
                EditorCapturePump(step);
                left -= step;
            }
        }

        private void EnsureBuiltAndShow(Transform parent = null)
        {
            if (!built) BuildVisuals(parent);
            else if (parent != null && overlayRoot != null && overlayRoot.transform.parent != parent)
                overlayRoot.transform.SetParent(parent, true);
            if (overlayRoot != null) overlayRoot.SetActive(true);
            ObserveWonder();
            BindEarth();
            ApplyLighting();
            ApplyEarthHaloProps();
            if (stardust != null && !stardust.isPlaying) stardust.Play(true);
        }

        private void Hide()
        {
            RestoreLighting();
            RestoreEarthProps();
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

        private void ObserveWonder()
        {
            observedWonder = FindFirstObjectByType<LunarCraterWonderController>();
            if (observedWonder != null)
            {
                wonderEarthObserved = observedWonder.HasEarthrise;
                wonderHareObserved = observedWonder.HasHare;
            }
            else
            {
                wonderEarthObserved = false;
                wonderHareObserved = false;
            }
        }

        private void StepLive(float dt)
        {
            clock += dt;
            StepHaloBreath(dt);
            TrackEarth();
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            Transform attach = parent != null ? parent : transform;
            overlayRoot = new GameObject(OverlayRootName);
            overlayRoot.transform.SetParent(attach, false);

            BuildCraterRimCasters();
            BuildStardust();
            BindEarth();
            BuildEarthHaloShells();

            built = true;
        }

        private void BuildCraterRimCasters()
        {
            craterRockCount = 0;
            for (int i = 0; i < CraterRimAnchors.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"CraterRimRock_{i}";
                DestroyCollider(go);
                go.transform.SetParent(overlayRoot.transform, false);
                Vector3 p = CraterRimAnchors[i];
                float h = 0.55f + (i % 3) * 0.18f;
                float w = 0.85f + (i % 2) * 0.25f;
                go.transform.position = p + new Vector3(0f, h * 0.45f, 0f);
                go.transform.localScale = new Vector3(w, h, w * 0.92f);
                go.transform.rotation = Quaternion.Euler(8f * i, 37f * i, -5f * i);

                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = Color.Lerp(Regolith, RockShade, 0.35f + (i % 3) * 0.15f)
                };
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.04f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.02f);
                ownedMats.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                craterRocks.Add(mr);
                craterRockCount++;

                // Low shadow catcher pad so knife-edge umbra reads on regolith even without APlus mesh.
                var pad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pad.name = $"CraterShadowPad_{i}";
                DestroyCollider(pad);
                pad.transform.SetParent(overlayRoot.transform, false);
                pad.transform.position = p + new Vector3(0f, 0.02f, 0f);
                pad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                pad.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                var padMr = pad.GetComponent<MeshRenderer>();
                var padMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = new Color(0.42f, 0.43f, 0.45f, 1f)
                };
                if (padMat.HasProperty("_Glossiness")) padMat.SetFloat("_Glossiness", 0.02f);
                ownedMats.Add(padMat);
                padMr.sharedMaterial = padMat;
                padMr.shadowCastingMode = ShadowCastingMode.Off;
                padMr.receiveShadows = true;
            }
        }

        private void BuildStardust()
        {
            var go = new GameObject("GRK28_StardustMotes");
            go.transform.SetParent(overlayRoot.transform, false);
            go.transform.position = new Vector3(0f, 16f, -8f);
            stardust = go.AddComponent<ParticleSystem>();
            var main = stardust.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            // PIT-01 Color32
            main.startColor = new ParticleSystem.MinMaxGradient(StarCore, StarBlue);

            var emission = stardust.emission;
            emission.rateOverTime = 42f;

            var shape = stardust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 22f, 36f);

            var col = stardust.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.90f, 0.93f, 1f), 0f),
                    new GradientColorKey(new Color(0.55f, 0.72f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.2f),
                    new GradientAlphaKey(0.55f, 0.7f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var sol = stardust.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.2f));

            var noise = stardust.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.15f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var pmat = new Material(ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                                    ?? Shader.Find("Particles/Standard Unlit")
                                    ?? Shader.Find("Sprites/Default"))
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            ParticleSoftTextureUtil.BindSoftAdditive(pmat);
            pmat.color = new Color(0.85f, 0.9f, 1f, 0.7f);
            if (pmat.HasProperty("_Color")) pmat.SetColor("_Color", pmat.color);
            ownedMats.Add(pmat);
            renderer.sharedMaterial = pmat;

            stardust.Play(true);
            stardustEmitterCount = 1;
        }

        private static readonly Vector3 WebEarthPos = new Vector3(-16.5f, 18.5f, -76f);
        private static readonly Vector3 WebEarthScale = new Vector3(25f, 25f, 1f);

        private Vector3 ResolveEarthWorld()
        {
            if (boundEarth != null)
            {
                var mr = boundEarth.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Bounds b = mr.bounds;
                    // APlus mesh_25_lunarEarth keeps transform at origin; authored verts live in the sky.
                    if (b.size.sqrMagnitude > 4f && b.center.sqrMagnitude > 4f)
                        return b.center;
                }
                if (boundEarth.position.sqrMagnitude > 4f)
                    return boundEarth.position;
            }
            return WebEarthPos;
        }

        private Vector3 ResolveEarthScale()
        {
            if (boundEarth != null)
            {
                var mr = boundEarth.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Bounds b = mr.bounds;
                    if (b.size.sqrMagnitude > 4f)
                    {
                        float s = Mathf.Max(b.size.x, b.size.y);
                        return new Vector3(s, s, 1f);
                    }
                }
                Vector3 ls = boundEarth.lossyScale;
                if (ls.x > 0.5f) return ls;
            }
            return WebEarthScale;
        }

        private void BindEarth()
        {
            boundEarth = null;
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            // Exact names only — never match VPM "EarthBase" ground slab (that poisoned halo tracking).
            string[] names =
            {
                EarthriseObjectName,   // GRK-09 billboard
                "LunarEarthrise",       // VenuePresetManager fallback billboard
                "mesh_25_lunarEarth",   // APlus baked earth mesh
                "lunarEarth",
            };
            for (int n = 0; n < names.Length && boundEarth == null; n++)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == names[n])
                    {
                        boundEarth = all[i];
                        break;
                    }
                }
            }
            if (boundEarth == null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null) continue;
                    // APlus child meshes are named mesh_##_lunarEarth
                    if (all[i].name.EndsWith("lunarEarth", System.StringComparison.Ordinal))
                    {
                        boundEarth = all[i];
                        break;
                    }
                }
            }
            wonderEarthObserved = boundEarth != null || (observedWonder != null && observedWonder.HasEarthrise);
        }

        private void BuildEarthHaloShells()
        {
            earthHaloShellCount = 0;
            Vector3 earthPos = ResolveEarthWorld();
            Quaternion earthRot = boundEarth != null
                ? boundEarth.rotation
                : Quaternion.Euler(0f, 180f, 0f);
            // Match planet visual size; APlus earth mesh often has lossyScale=1 with large authored verts.
            Vector3 earthScale = ResolveEarthScale();

            Texture2D soft = BuildSoftHaloTexture();
            ownedTex.Add(soft);

            earthHaloOuter = BuildHaloDisc("GRK28_EarthAtmoHaloOuter", earthPos, earthRot,
                earthScale * 1.22f, HaloCyan, 0.55f, soft);
            earthHaloInner = BuildHaloDisc("GRK28_EarthAtmoHaloInner", earthPos, earthRot,
                earthScale * 1.08f, HaloBlue, 0.70f, soft);
            earthHaloShellCount = 2;
        }

        private readonly List<Texture2D> ownedTex = new List<Texture2D>(4);

        private Texture2D BuildSoftHaloTexture()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float cx = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - cx) / cx;
                float dy = (y - cx) / cx;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // Ring: transparent inside planet, bright near limb, fall off outside.
                float inner = Mathf.SmoothStep(0.72f, 0.96f, r);   // start near limb
                float outer = 1f - Mathf.SmoothStep(0.98f, 1.35f, r);
                float a = Mathf.Clamp01(inner * outer);
                // Soft blue body for additive unlit
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            return tex;
        }

        private MeshRenderer BuildHaloDisc(string name, Vector3 pos, Quaternion rot, Vector3 scale,
            Color32 tint, float alpha, Texture2D soft)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            DestroyCollider(go);
            go.transform.SetParent(overlayRoot.transform, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;

            var mr = go.GetComponent<MeshRenderer>();
            var sh = Shader.Find("Particles/Standard Unlit")
                     ?? Shader.Find("Sprites/Default")
                     ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            Color c = tint;
            c.a = alpha;
            mat.color = c;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", soft);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", soft);
            // Additive-ish: avoid solid blue rectangle fighting the planet albedo.
            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 1f); // fade / transparent-ish for Particles Standard Unlit variants
            }
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3100;
            ownedMats.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return mr;
        }

        private void TrackEarth()
        {
            if (boundEarth == null) BindEarth();
            Vector3 earthPos = ResolveEarthWorld();
            Quaternion earthRot = boundEarth != null
                ? boundEarth.rotation
                : Quaternion.Euler(0f, 180f, 0f);
            if (earthHaloOuter != null)
            {
                earthHaloOuter.transform.position = earthPos;
                earthHaloOuter.transform.rotation = earthRot;
            }
            if (earthHaloInner != null)
            {
                earthHaloInner.transform.position = earthPos;
                earthHaloInner.transform.rotation = earthRot;
            }
        }

        private void StepHaloBreath(float dt)
        {
            if (haloBlock == null) haloBlock = new MaterialPropertyBlock();
            float pulse = 0.92f + 0.08f * Mathf.Sin(clock * 0.35f);
            ApplyHaloPulse(earthHaloOuter, pulse * 0.85f);
            ApplyHaloPulse(earthHaloInner, pulse);
        }

        private void ApplyHaloPulse(MeshRenderer mr, float mul)
        {
            if (mr == null) return;
            mr.GetPropertyBlock(haloBlock);
            Color baseCol = mr.sharedMaterial != null ? mr.sharedMaterial.color : new Color(0.4f, 0.6f, 1f, 0.3f);
            baseCol.a = Mathf.Clamp01(baseCol.a * mul);
            haloBlock.SetColor("_Color", baseCol);
            mr.SetPropertyBlock(haloBlock);
        }

        private void ApplyEarthHaloProps()
        {
            if (boundEarth == null) return;
            var mr = boundEarth.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null) return;
            var mat = mr.sharedMaterial;
            if (earthBlock == null) earthBlock = new MaterialPropertyBlock();
            mr.GetPropertyBlock(earthBlock);

            // Soften the gap only when shader exposes the GRK-28 knobs; otherwise leave GRK-09 alone.
            if (mat.HasProperty("_HaloTight"))
            {
                if (!earthPropsTouched)
                {
                    prevHaloTight = mat.GetFloat("_HaloTight");
                    prevHaloGain = mat.HasProperty("_HaloGain") ? mat.GetFloat("_HaloGain") : 1f;
                }
                // Tighter + slightly stronger blue atmospheric rim (Apollo earthrise gap).
                mat.SetFloat("_HaloTight", 11.5f);
                if (mat.HasProperty("_HaloGain")) mat.SetFloat("_HaloGain", 1.45f);
                earthPropsTouched = true;
            }
        }

        private void RestoreEarthProps()
        {
            if (!earthPropsTouched || boundEarth == null) return;
            var mr = boundEarth.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
            {
                var mat = mr.sharedMaterial;
                if (mat.HasProperty("_HaloTight")) mat.SetFloat("_HaloTight", prevHaloTight);
                if (mat.HasProperty("_HaloGain")) mat.SetFloat("_HaloGain", prevHaloGain);
            }
            earthPropsTouched = false;
        }

        private void ApplyLighting()
        {
            if (lightingApplied) return;

            if (!hadAmbientSnapshot)
            {
                prevAmbientMode = RenderSettings.ambientMode;
                prevAmbientLight = RenderSettings.ambientLight;
                prevFog = RenderSettings.fog;
                prevFogColor = RenderSettings.fogColor;
                prevFogDensity = RenderSettings.fogDensity;
                prevFogMode = RenderSettings.fogMode;
                hadAmbientSnapshot = true;
            }

            // Web lunarCrater: ambient.intensity≈0.08, sun≈2.02, hard vacuum umbra.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.10f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.01f, 0.01f, 0.03f);
            RenderSettings.fogDensity = 0.004f;

            boundKeyLight = FindKeyLight();
            if (boundKeyLight != null)
            {
                if (!hadKeySnapshot)
                {
                    prevKeyShadows = boundKeyLight.shadows;
                    prevKeyShadowStrength = boundKeyLight.shadowStrength;
                    prevKeyIntensity = boundKeyLight.intensity;
                    prevKeyColor = boundKeyLight.color;
                    prevKeyType = boundKeyLight.type;
                    prevKeyRotation = boundKeyLight.transform.rotation;
                    hadKeySnapshot = true;
                }
                boundKeyLight.type = LightType.Directional;
                boundKeyLight.color = new Color(1f, 0.995f, 0.97f);
                boundKeyLight.intensity = Mathf.Max(boundKeyLight.intensity, 2.02f);
                // Hard shadows = knife-edge vacuum (Web shadow.radius≈0.8 → Unity Hard).
                boundKeyLight.shadows = LightShadows.Hard;
                boundKeyLight.shadowStrength = 1f;
                boundKeyLight.shadowBias = 0.0004f;
                boundKeyLight.shadowNormalBias = 0.01f;
                // Low Apollo sun angle ≈ Web sun.position (-22, 10, -4)
                boundKeyLight.transform.rotation = Quaternion.LookRotation(
                    new Vector3(22f, -10f, 4f).normalized, Vector3.up);
            }

            lightingApplied = true;
        }

        private void RestoreLighting()
        {
            if (!lightingApplied) return;
            if (hadAmbientSnapshot)
            {
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientLight = prevAmbientLight;
                RenderSettings.fog = prevFog;
                RenderSettings.fogColor = prevFogColor;
                RenderSettings.fogDensity = prevFogDensity;
                RenderSettings.fogMode = prevFogMode;
            }
            if (hadKeySnapshot && boundKeyLight != null)
            {
                boundKeyLight.shadows = prevKeyShadows;
                boundKeyLight.shadowStrength = prevKeyShadowStrength;
                boundKeyLight.intensity = prevKeyIntensity;
                boundKeyLight.color = prevKeyColor;
                boundKeyLight.type = prevKeyType;
                boundKeyLight.transform.rotation = prevKeyRotation;
            }
            lightingApplied = false;
            hadAmbientSnapshot = false;
            hadKeySnapshot = false;
            boundKeyLight = null;
        }

        private static Light FindKeyLight()
        {
            Light best = null;
            float bestScore = -1f;
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (l == null || !l.enabled) continue;
                if (l.type != LightType.Directional) continue;
                float score = l.intensity;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = l;
                }
            }
            return best;
        }

        private void TeardownVisuals()
        {
            RestoreLighting();
            RestoreEarthProps();
            if (overlayRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(overlayRoot);
                else Object.DestroyImmediate(overlayRoot);
            }
            overlayRoot = null;
            stardust = null;
            earthHaloOuter = null;
            earthHaloInner = null;
            boundEarth = null;
            craterRocks.Clear();
            for (int i = 0; i < ownedMats.Count; i++)
            {
                if (ownedMats[i] == null) continue;
                if (Application.isPlaying) Object.Destroy(ownedMats[i]);
                else Object.DestroyImmediate(ownedMats[i]);
            }
            ownedMats.Clear();
            for (int i = 0; i < ownedTex.Count; i++)
            {
                if (ownedTex[i] == null) continue;
                if (Application.isPlaying) Object.Destroy(ownedTex[i]);
                else Object.DestroyImmediate(ownedTex[i]);
            }
            ownedTex.Clear();
            craterRockCount = 0;
            stardustEmitterCount = 0;
            earthHaloShellCount = 0;
            built = false;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }
    }
}
