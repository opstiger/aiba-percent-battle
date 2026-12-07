using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-27 · Exclusive rainforest moss wet-sheen / creek reflection / vine breeze overlay.
    /// Composes with GRK-11 <see cref="RainforestLifeAndMistController"/> — does NOT rewrite
    /// that file, does NOT dual-mount a second canopy/mist controller (PIT-04).
    /// HARD AGY-S6 keep-out: no moss / stream / vine inside the broadcast / shot / corner → rim
    /// sightline corridor (cams (-9.5,4.2,4.5)/(0,2.35,4.6)/(7.4,2.2,-6.5) → rim (0,3.05,-8.36);
    /// corridor box x[-2.2,2.2] y[2.3,4.6] z[-8.2,4.0]). Placement stays at court edges /
    /// far basin / high canopy hangers.
    /// Web baseline: 71d3509 / v2.49.16 rainforest.js (moss litter / leafSway / forestFloor pools).
    /// Auto-mount RuntimeInitialize; rainforest only; pause via IsGameplayPaused || IsInMenu;
    /// leave via GrkVenueFxLifecycle.HideRoot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RainforestMossStreamVineOverlay : MonoBehaviour
    {
        public const string WebBaseline = "71d3509 / v2.49.16 rainforest.js moss litter + leafSway + forestFloor pools";
        public const string OverlayRootName = "GRK27_MossStreamVineRoot";
        public const string TargetVenueId = "rainforest";

        // Edge / far placements — all pass IsPlacementSightlineSafe (documented keep-out).
        private static readonly Vector3[] MossCenters =
        {
            new Vector3(-7.4f, 0.045f, -2.8f),
            new Vector3(-8.1f, 0.045f, 1.6f),
            new Vector3(-6.8f, 0.045f, -9.6f),
            new Vector3(7.6f, 0.045f, -4.2f),
            new Vector3(8.2f, 0.045f, 0.8f),
            new Vector3(7.1f, 0.045f, -11.4f),
            new Vector3(-9.2f, 0.05f, -18.5f),
            new Vector3(9.0f, 0.05f, -22.0f),
            new Vector3(-6.2f, 0.045f, 5.8f),
            new Vector3(6.4f, 0.045f, 6.2f),
        };

        // Left basin creek toward distant waterfall (GRK-11 waterfall ≈ (-12.8, 7.45, -56.3)).
        private static readonly Vector3[] StreamSpine =
        {
            new Vector3(-9.6f, 0.03f, -10.5f),
            new Vector3(-10.2f, 0.025f, -16.0f),
            new Vector3(-10.8f, 0.02f, -22.5f),
            new Vector3(-11.3f, 0.02f, -29.0f),
            new Vector3(-11.8f, 0.018f, -36.0f),
            new Vector3(-12.2f, 0.015f, -43.5f),
        };

        // High canopy hangers on sidelines — tips stay outside corridor.
        private static readonly Vector3[] VineAnchors =
        {
            new Vector3(-8.6f, 9.2f, -3.5f),
            new Vector3(-9.1f, 10.4f, -12.0f),
            new Vector3(8.8f, 9.5f, -5.0f),
            new Vector3(9.3f, 10.8f, -14.5f),
            new Vector3(-10.2f, 11.2f, -24.0f),
            new Vector3(10.0f, 11.0f, -26.5f),
        };

        private static readonly Color32 MossGreenA = new Color32(38, 72, 36, 210);
        private static readonly Color32 MossGreenB = new Color32(62, 98, 48, 200);
        private static readonly Color32 WetSpec = new Color32(170, 210, 170, 255);
        private static readonly Color32 StreamDeep = new Color32(28, 78, 86, 190);
        private static readonly Color32 StreamLite = new Color32(92, 168, 164, 140);
        private static readonly Color32 FoamWhite = new Color32(220, 236, 232, 160);
        private static readonly Color32 VineGreen = new Color32(48, 96, 44, 255);
        private static readonly Color32 VineLeaf = new Color32(96, 158, 62, 240);

        private VenuePresetManager venueManager;
        private TrainingGymRackRushDriver liveDriver;
        private RainforestLifeAndMistController observedLife;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceActive;
        private bool forceRebuild;
        private bool built;
        private bool lastPaused;
        private float clock;

        private GameObject overlayRoot;
        private readonly List<Renderer> mossRenderers = new List<Renderer>(16);
        private readonly List<Renderer> streamRenderers = new List<Renderer>(16);
        private readonly List<ParticleSystem> streamSparkles = new List<ParticleSystem>(8);
        private readonly List<Transform> vineSegments = new List<Transform>(64);
        private readonly List<float> vinePhases = new List<float>(64);
        private readonly List<Quaternion> vineRestLocal = new List<Quaternion>(64);
        private readonly List<Material> ownedMats = new List<Material>(32);
        private readonly List<Texture2D> ownedTex = new List<Texture2D>(8);
        private MaterialPropertyBlock mossBlock;
        private MaterialPropertyBlock streamBlock;
        private int mossPatchCount;
        private int streamSegmentCount;
        private int vineStrandCount;
        private int lifeGodRaysObserved = -1;
        private int lifeButterfliesObserved = -1;

        public bool IsBuilt => built;
        public bool IsActiveForRainforest => built && overlayRoot != null && overlayRoot.activeSelf;
        public bool IsPaused => lastPaused;
        public int MossPatchCount => mossPatchCount;
        public int StreamSegmentCount => streamSegmentCount;
        public int VineStrandCount => vineStrandCount;
        public int StreamSparkleEmitterCount => streamSparkles.Count;
        public int LifeGodRaysObserved => lifeGodRaysObserved;
        public int LifeButterfliesObserved => lifeButterfliesObserved;
        public GameObject FxRoot => overlayRoot;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(overlayRoot);
        public float Clock => clock;
        public Vector3 PrimaryMossWorld =>
            mossPatchCount > 0 && mossRenderers.Count > 0 && mossRenderers[0] != null
                ? mossRenderers[0].transform.position
                : MossCenters[0];
        public Vector3 PrimaryStreamWorld =>
            streamSegmentCount > 0 && streamRenderers.Count > 0 && streamRenderers[0] != null
                ? streamRenderers[0].transform.position
                : StreamSpine[2];
        public Vector3 PrimaryVineWorld =>
            vineStrandCount > 0 && vineSegments.Count > 0 && vineSegments[0] != null
                ? vineSegments[0].position
                : VineAnchors[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<RainforestMossStreamVineOverlay>() != null) return;
            var host = new GameObject("RainforestMossStreamVineOverlay");
            DontDestroyOnLoad(host);
            host.AddComponent<RainforestMossStreamVineOverlay>();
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
            bool want = active == VenuePresetKind.Rainforest;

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
            lastVenue = VenuePresetKind.Rainforest;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
            ObserveLife();
        }

        public void ForceDeactivateForVerify()
        {
            forceActive = false;
            Hide();
        }

        public void ResetOnSwitch()
        {
            clock = 0f;
            RestoreVineRests();
            ClearMpb();
            GrkVenueFxLifecycle.StopAndClearParticlesUnder(overlayRoot);
            if (overlayRoot != null && IsActiveForRainforest)
            {
                for (int i = 0; i < streamSparkles.Count; i++)
                    if (streamSparkles[i] != null) streamSparkles[i].Play(true);
            }
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            for (int i = 0; i < streamSparkles.Count; i++)
                GrkVenueFxLifecycle.GateParticleSimulation(streamSparkles[i], !paused);
        }

        public void EditorCapturePump(float dt)
        {
            float step = Mathf.Max(0f, dt);
            if (!lastPaused)
            {
                clock += step;
                StepMossSheen(step);
                StepStreamFlow(step);
                StepVines(step);
            }
            for (int i = 0; i < streamSparkles.Count; i++)
                if (streamSparkles[i] != null) streamSparkles[i].Simulate(step, true, false, true);
        }

        public void WarmParticles(float seconds = 4.0f)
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
            StepMossSheen(step);
            StepStreamFlow(step);
            StepVines(step);
        }

        private void EnsureBuiltAndShow(Transform parent = null)
        {
            if (!built) BuildVisuals(parent);
            else if (parent != null && overlayRoot != null && overlayRoot.transform.parent != parent)
                overlayRoot.transform.SetParent(parent, true);
            if (overlayRoot != null) overlayRoot.SetActive(true);
            ObserveLife();
        }

        private void Hide()
        {
            RestoreVineRests();
            ClearMpb();
            GrkVenueFxLifecycle.HideRoot(overlayRoot);
        }

        private void ResolveRefs()
        {
            if (venueManager == null)
                venueManager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (observedLife == null)
                observedLife = FindFirstObjectByType<RainforestLifeAndMistController>();
        }

        private void SyncPause()
        {
            bool paused = liveDriver != null && (liveDriver.IsGameplayPaused || liveDriver.IsInMenu);
            if (paused == lastPaused) return;
            SetPaused(paused);
        }

        private void ObserveLife()
        {
            if (observedLife == null)
                observedLife = FindFirstObjectByType<RainforestLifeAndMistController>();
            if (observedLife != null)
            {
                lifeGodRaysObserved = observedLife.GodRayCount;
                lifeButterfliesObserved = observedLife.ButterflyCount;
            }
            else
            {
                lifeGodRaysObserved = 0;
                lifeButterfliesObserved = 0;
            }
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();
            overlayRoot = new GameObject(OverlayRootName);
            if (parent != null) overlayRoot.transform.SetParent(parent, false);
            else DontDestroyOnLoad(overlayRoot);

            mossBlock = new MaterialPropertyBlock();
            streamBlock = new MaterialPropertyBlock();

            BuildMossPatches();
            BuildStream();
            BuildVines();

            built = true;
            Debug.Log(
                $"[GRK-27] moss={mossPatchCount} streamSeg={streamSegmentCount} vines={vineStrandCount} " +
                "agyS6KeepOut=1 (edges/far-basin/high hangers only)");
        }

        private void BuildMossPatches()
        {
            var mossGroup = new GameObject("GRK27_MossPatches");
            mossGroup.transform.SetParent(overlayRoot.transform, false);

            Texture2D soft = MakeSoftDiscTex(64);
            ownedTex.Add(soft);

            for (int i = 0; i < MossCenters.Length; i++)
            {
                Vector3 c = MossCenters[i];
                if (!IsPlacementSightlineSafe(c))
                {
                    Debug.LogWarning($"[GRK-27] skipped moss {i} at {c}: AGY-S6 keep-out");
                    continue;
                }

                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"GRK27_Moss_{i}";
                DestroyCollider(go);
                go.transform.SetParent(mossGroup.transform, false);
                go.transform.position = c;
                go.transform.rotation = Quaternion.Euler(90f, i * 17f, 0f);
                float s = 1.05f + (i % 3) * 0.28f;
                go.transform.localScale = new Vector3(s, s * 0.70f, 1f);

                var mr = go.GetComponent<MeshRenderer>();
                Color mc = Color32.Lerp(MossGreenA, MossGreenB, (i % 5) / 4f);
                mc.a = 0.88f;
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = mc,
                    mainTexture = soft
                };
                // Soft litter bed — alpha so APlus moss litter still reads underneath.
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.86f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.86f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.12f, 0.22f, 0.08f) * 0.45f);
                }
                ownedMats.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                mossRenderers.Add(mr);
                mossPatchCount++;

                // Secondary tuft for denser wet litter bed.
                if (i % 2 == 0)
                {
                    var tuft = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tuft.name = $"GRK27_MossTuft_{i}";
                    DestroyCollider(tuft);
                    tuft.transform.SetParent(mossGroup.transform, false);
                    Vector3 tp = c + new Vector3(0.45f * ((i % 2) * 2 - 1), 0.01f, 0.35f);
                    if (!IsPlacementSightlineSafe(tp))
                    {
                        if (Application.isPlaying) Object.Destroy(tuft); else Object.DestroyImmediate(tuft);
                        continue;
                    }
                    tuft.transform.position = tp;
                    tuft.transform.rotation = Quaternion.Euler(90f, -i * 23f, 0f);
                    tuft.transform.localScale = new Vector3(0.7f, 0.55f, 1f);
                    var tmr = tuft.GetComponent<MeshRenderer>();
                    tmr.sharedMaterial = mat;
                    tmr.shadowCastingMode = ShadowCastingMode.Off;
                    mossRenderers.Add(tmr);
                }
            }
        }

        private void BuildStream()
        {
            var streamGroup = new GameObject("GRK27_StreamCreek");
            streamGroup.transform.SetParent(overlayRoot.transform, false);

            Texture2D soft = MakeSoftDiscTex(48);
            ownedTex.Add(soft);

            for (int i = 0; i < StreamSpine.Length - 1; i++)
            {
                Vector3 a = StreamSpine[i];
                Vector3 b = StreamSpine[i + 1];
                Vector3 mid = (a + b) * 0.5f;
                if (!IsPlacementSightlineSafe(mid) || !IsPlacementSightlineSafe(a) || !IsPlacementSightlineSafe(b))
                {
                    Debug.LogWarning($"[GRK-27] skipped stream seg {i}: AGY-S6 keep-out");
                    continue;
                }

                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 0.05f) continue;

                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"GRK27_StreamSeg_{i}";
                DestroyCollider(go);
                go.transform.SetParent(streamGroup.transform, false);
                go.transform.position = mid + Vector3.up * 0.01f;
                // Flat on ground, long axis along creek.
                Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                go.transform.localScale = new Vector3(1.55f + (i % 2) * 0.25f, len * 1.05f, 1f);

                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = Color.Lerp(
                        new Color(StreamDeep.r / 255f, StreamDeep.g / 255f, StreamDeep.b / 255f, 0.72f),
                        new Color(StreamLite.r / 255f, StreamLite.g / 255f, StreamLite.b / 255f, 0.55f),
                        (i % 3) / 2f)
                };
                // Transparent-ish wet water look.
                mat.SetFloat("_Mode", 3f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.92f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.92f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.10f, 0.22f, 0.24f) * 0.25f);
                }
                ownedMats.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                streamRenderers.Add(mr);
                streamSegmentCount++;

                // Flow sparkles along segment.
                var spark = BuildStreamSparkle($"GRK27_StreamSparkle_{i}", streamGroup.transform, mid, dir.normalized);
                streamSparkles.Add(spark);
            }

            // Far pool near waterfall basin — reflective disc, still outside rim corridor.
            Vector3 poolPos = new Vector3(-12.0f, 0.02f, -48.5f);
            if (IsPlacementSightlineSafe(poolPos))
            {
                var pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pool.name = "GRK27_StreamPool";
                DestroyCollider(pool);
                pool.transform.SetParent(streamGroup.transform, false);
                pool.transform.position = poolPos;
                pool.transform.localScale = new Vector3(4.2f, 0.02f, 3.4f);
                var pmr = pool.GetComponent<MeshRenderer>();
                var pmat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"))
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    color = new Color(0.18f, 0.38f, 0.40f, 0.75f)
                };
                pmat.SetFloat("_Mode", 3f);
                pmat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                pmat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                pmat.SetInt("_ZWrite", 0);
                pmat.EnableKeyword("_ALPHABLEND_ON");
                pmat.renderQueue = 3000;
                if (pmat.HasProperty("_Metallic")) pmat.SetFloat("_Metallic", 0.65f);
                if (pmat.HasProperty("_Glossiness")) pmat.SetFloat("_Glossiness", 0.95f);
                if (pmat.HasProperty("_EmissionColor"))
                {
                    pmat.EnableKeyword("_EMISSION");
                    pmat.SetColor("_EmissionColor", new Color(0.12f, 0.26f, 0.28f) * 0.3f);
                }
                ownedMats.Add(pmat);
                pmr.sharedMaterial = pmat;
                pmr.shadowCastingMode = ShadowCastingMode.Off;
                streamRenderers.Add(pmr);
                streamSegmentCount++;
            }
        }

        private ParticleSystem BuildStreamSparkle(string name, Transform parent, Vector3 pos, Vector3 flowDir)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 0.08f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            // PIT-01 Color32
            main.startColor = new ParticleSystem.MinMaxGradient(FoamWhite, StreamLite);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.02f;

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.9f, 0.05f, 1.6f);

            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(flowDir.x * 0.4f - 0.1f, flowDir.x * 0.4f + 0.1f);
            vol.y = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            vol.z = new ParticleSystem.MinMaxCurve(flowDir.z * 0.55f - 0.1f, flowDir.z * 0.55f + 0.15f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.85f, 0.95f, 0.92f), 0f),
                    new GradientColorKey(new Color(0.35f, 0.65f, 0.62f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0f),
                    new GradientAlphaKey(0.75f, 0.25f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeParticleMat(new Color(0.75f, 0.90f, 0.88f, 0.55f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private void BuildVines()
        {
            var vineGroup = new GameObject("GRK27_VineStrands");
            vineGroup.transform.SetParent(overlayRoot.transform, false);

            // Unlit/emissive so hanging strands still read under dense APlus canopy shade.
            Shader unlit = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var vineMat = new Material(unlit)
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.22f, 0.48f, 0.18f, 1f)
            };
            ownedMats.Add(vineMat);

            var leafMat = new Material(Shader.Find("Standard") ?? unlit)
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color(0.42f, 0.72f, 0.28f, 1f)
            };
            if (leafMat.HasProperty("_Glossiness")) leafMat.SetFloat("_Glossiness", 0.55f);
            if (leafMat.HasProperty("_EmissionColor"))
            {
                leafMat.EnableKeyword("_EMISSION");
                leafMat.SetColor("_EmissionColor", new Color(0.18f, 0.32f, 0.08f) * 0.55f);
            }
            ownedMats.Add(leafMat);

            for (int i = 0; i < VineAnchors.Length; i++)
            {
                Vector3 anchor = VineAnchors[i];
                if (!IsPlacementSightlineSafe(anchor))
                {
                    Debug.LogWarning($"[GRK-27] skipped vine {i}: AGY-S6 keep-out");
                    continue;
                }

                var strand = new GameObject($"GRK27_VineStrand_{i}");
                strand.transform.SetParent(vineGroup.transform, false);
                strand.transform.position = anchor;
                vineStrandCount++;

                int segs = 5 + (i % 2);
                Transform parentSeg = strand.transform;
                for (int s = 0; s < segs; s++)
                {
                    var seg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    seg.name = $"GRK27_VineSeg_{i}_{s}";
                    DestroyCollider(seg);
                    seg.transform.SetParent(parentSeg, false);
                    float drop = 1.15f + (s % 2) * 0.18f;
                    seg.transform.localPosition = s == 0
                        ? new Vector3(0f, -drop * 0.5f, 0f)
                        : new Vector3(0.02f * ((s % 2) * 2 - 1), -drop, 0.01f);
                    seg.transform.localScale = new Vector3(0.22f, drop * 0.55f, 0.22f);
                    var smr = seg.GetComponent<MeshRenderer>();
                    smr.sharedMaterial = vineMat;
                    smr.shadowCastingMode = ShadowCastingMode.Off;

                    // Tip of hanging vine must also stay out of corridor.
                    Vector3 tipWorld = seg.transform.position + Vector3.down * drop;
                    if (!IsPlacementSightlineSafe(tipWorld) && tipWorld.y < 5.5f && Mathf.Abs(tipWorld.x) < 3.5f)
                    {
                        if (Application.isPlaying) Object.Destroy(seg); else Object.DestroyImmediate(seg);
                        break;
                    }

                    vineSegments.Add(seg.transform);
                    vinePhases.Add(i * 1.37f + s * 0.63f);
                    vineRestLocal.Add(seg.transform.localRotation);

                    // Occasional leaf blade
                    if (s % 2 == 1)
                    {
                        var leaf = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        leaf.name = $"GRK27_VineLeaf_{i}_{s}";
                        DestroyCollider(leaf);
                        leaf.transform.SetParent(seg.transform, false);
                        leaf.transform.localPosition = new Vector3(0.12f, 0f, 0f);
                        leaf.transform.localRotation = Quaternion.Euler(15f, 40f, 25f);
                        leaf.transform.localScale = new Vector3(1.05f, 0.48f, 1f);
                        var lmr = leaf.GetComponent<MeshRenderer>();
                        lmr.sharedMaterial = leafMat;
                        lmr.shadowCastingMode = ShadowCastingMode.Off;
                        vineSegments.Add(leaf.transform);
                        vinePhases.Add(i * 2.1f + s * 0.9f + 0.4f);
                        vineRestLocal.Add(leaf.transform.localRotation);
                    }

                    parentSeg = seg.transform;
                }
            }
        }

        private void StepMossSheen(float dt)
        {
            if (mossRenderers.Count == 0) return;
            _ = dt;
            float pulse = 0.55f + 0.45f * Mathf.Sin(clock * 1.35f);
            Color wet = Color.Lerp(
                new Color(WetSpec.r / 255f, WetSpec.g / 255f, WetSpec.b / 255f),
                new Color(MossGreenB.r / 255f, MossGreenB.g / 255f, MossGreenB.b / 255f),
                0.35f);
            Color emit = new Color(0.10f, 0.18f, 0.08f) * (0.20f + 0.25f * pulse);
            for (int i = 0; i < mossRenderers.Count; i++)
            {
                var r = mossRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mossBlock);
                if (r.sharedMaterial != null)
                {
                    if (r.sharedMaterial.HasProperty("_Glossiness"))
                        mossBlock.SetFloat("_Glossiness", Mathf.Lerp(0.62f, 0.92f, pulse));
                    if (r.sharedMaterial.HasProperty("_Smoothness"))
                        mossBlock.SetFloat("_Smoothness", Mathf.Lerp(0.62f, 0.92f, pulse));
                    if (r.sharedMaterial.HasProperty("_EmissionColor"))
                        mossBlock.SetColor("_EmissionColor", emit);
                    if (r.sharedMaterial.HasProperty("_Color"))
                        mossBlock.SetColor("_Color", Color.Lerp(r.sharedMaterial.color, wet, 0.25f * pulse));
                }
                r.SetPropertyBlock(mossBlock);
            }
        }

        private void StepStreamFlow(float dt)
        {
            if (streamRenderers.Count == 0) return;
            _ = dt;
            float flow = clock * 0.85f;
            float shimmer = 0.5f + 0.5f * Mathf.Sin(flow * 2.4f);
            Color emit = new Color(0.12f, 0.28f, 0.30f) * (0.18f + 0.22f * shimmer);
            for (int i = 0; i < streamRenderers.Count; i++)
            {
                var r = streamRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(streamBlock);
                if (r.sharedMaterial != null)
                {
                    if (r.sharedMaterial.HasProperty("_Glossiness"))
                        streamBlock.SetFloat("_Glossiness", Mathf.Lerp(0.82f, 0.98f, shimmer));
                    if (r.sharedMaterial.HasProperty("_Smoothness"))
                        streamBlock.SetFloat("_Smoothness", Mathf.Lerp(0.82f, 0.98f, shimmer));
                    if (r.sharedMaterial.HasProperty("_Metallic"))
                        streamBlock.SetFloat("_Metallic", Mathf.Lerp(0.45f, 0.72f, shimmer));
                    if (r.sharedMaterial.HasProperty("_EmissionColor"))
                        streamBlock.SetColor("_EmissionColor", emit);
                    // Fake scroll via slight color phase per segment.
                    if (r.sharedMaterial.HasProperty("_Color"))
                    {
                        float phase = 0.5f + 0.5f * Mathf.Sin(flow + i * 0.7f);
                        Color baseC = r.sharedMaterial.color;
                        streamBlock.SetColor("_Color", Color.Lerp(baseC, new Color(0.45f, 0.75f, 0.72f, baseC.a), phase * 0.35f));
                    }
                }
                r.SetPropertyBlock(streamBlock);
            }
        }

        private void StepVines(float dt)
        {
            _ = dt;
            float t = clock;
            float breeze = 0.85f + 0.25f * Mathf.Sin(t * 0.92f) + 0.15f * Mathf.Sin(t * 0.41f + 1.7f);
            for (int i = 0; i < vineSegments.Count; i++)
            {
                Transform tr = vineSegments[i];
                if (tr == null) continue;
                float phase = vinePhases[i];
                float sway = Mathf.Sin(t * 2.15f + phase) * 7.5f * breeze;
                float twist = Mathf.Sin(t * 1.35f + phase * 0.6f) * 4.2f * breeze;
                Quaternion rest = i < vineRestLocal.Count ? vineRestLocal[i] : Quaternion.identity;
                // Web leafSway-ish: stronger lateral at tips (deeper children already nested).
                tr.localRotation = rest * Quaternion.Euler(sway * 0.35f, twist * 0.25f, sway);
            }
        }

        private void RestoreVineRests()
        {
            for (int i = 0; i < vineSegments.Count; i++)
            {
                if (vineSegments[i] == null) continue;
                if (i < vineRestLocal.Count)
                    vineSegments[i].localRotation = vineRestLocal[i];
            }
        }

        private void ClearMpb()
        {
            for (int i = 0; i < mossRenderers.Count; i++)
                if (mossRenderers[i] != null) mossRenderers[i].SetPropertyBlock(null);
            for (int i = 0; i < streamRenderers.Count; i++)
                if (streamRenderers[i] != null) streamRenderers[i].SetPropertyBlock(null);
        }

        /// <summary>
        /// AGY-S6 keep-out shared with GRK-11: reject points that sit in the broadcast corridor
        /// or too close to cam→rim segments at player/hoop height.
        /// </summary>
        public static bool IsPlacementSightlineSafe(Vector3 p)
        {
            bool inCorridor =
                p.x >= -2.2f && p.x <= 2.2f &&
                p.y >= 2.3f && p.y <= 4.6f &&
                p.z >= -8.2f && p.z <= 4.0f;
            if (inCorridor) return false;

            // Also reject low clutter right in front of the hoop / mid-court paint.
            bool inPaintKeepOut =
                p.x >= -3.2f && p.x <= 3.2f &&
                p.y <= 3.8f &&
                p.z >= -10.5f && p.z <= 3.5f;
            if (inPaintKeepOut) return false;

            if (DistancePointToSegment(p, RainforestLifeAndMistController.Agys6BroadcastCam, RainforestLifeAndMistController.Agys6Rim) < 1.25f && p.y < 6.5f)
                return false;
            if (DistancePointToSegment(p, RainforestLifeAndMistController.Agys6ShotCam, RainforestLifeAndMistController.Agys6Rim) < 1.05f && p.y < 6.0f)
                return false;
            if (DistancePointToSegment(p, RainforestLifeAndMistController.Agys6CornerCam, RainforestLifeAndMistController.Agys6Rim) < 1.05f && p.y < 5.5f)
                return false;

            return true;
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float denom = ab.sqrMagnitude;
            if (denom < 1e-6f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / denom);
            return Vector3.Distance(p, a + ab * t);
        }

        private Material MakeParticleMat(Color tint)
        {
            Shader sh = Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, color = tint };
            Texture2D soft = MakeSoftDiscTex(32);
            ownedTex.Add(soft);
            mat.mainTexture = soft;
            ownedMats.Add(mat);
            return mat;
        }

        private static Texture2D MakeSoftDiscTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }

        private void TeardownVisuals()
        {
            ClearMpb();
            if (overlayRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(overlayRoot);
                else Object.DestroyImmediate(overlayRoot);
            }
            overlayRoot = null;
            mossRenderers.Clear();
            streamRenderers.Clear();
            streamSparkles.Clear();
            vineSegments.Clear();
            vinePhases.Clear();
            vineRestLocal.Clear();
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
            mossPatchCount = 0;
            streamSegmentCount = 0;
            vineStrandCount = 0;
            built = false;
        }
    }
}
