using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-08 · Exclusive hoop / backboard / rim / net hit feedback port of Web
    /// <c>src/rendering/hoop-dynamics.js</c> (frozen 71d3509 / v2.49.16).
    ///
    /// Visual language (not a rigid whole-net wobble):
    /// - Swish / make → traveling wave down NetStrand_* (cloth) or chain links
    /// - Brick / miss → rim pitch/roll spring + glass backboard micro-shiver + brief reflection flash
    /// - walkingCastle → also forwards to <see cref="WalkingCastleAtmosphereController.TriggerNetSwish"/>
    ///   and applies per-link metal sway (fills gap vs AGY-S7 whole-root rigid wobble; PIT-04)
    ///
    /// Auto-mounts via RuntimeInitialize; subscribes to RackRush NoticePublished like
    /// <see cref="BallStreakTrailGymHook"/>. Does not edit dirty shared files.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HoopNetSwishDynamicsController : MonoBehaviour
    {
        private struct Spring
        {
            public float a;
            public float v;
            public float w;
            public float z;

            public static Spring Create(float freqHz, float zeta) =>
                new Spring { a = 0f, v = 0f, w = 2f * Mathf.PI * freqHz, z = zeta };

            public void Tune(float freqHz, float zeta)
            {
                w = 2f * Mathf.PI * freqHz;
                z = zeta;
            }

            public void Step(float dt)
            {
                float acc = -w * w * a - 2f * z * w * v;
                v += acc * dt;
                a += v * dt;
                if (Mathf.Abs(a) < 1e-5f && Mathf.Abs(v) < 1e-4f)
                {
                    a = 0f;
                    v = 0f;
                }
            }

            public void ClampVel(float max) => v = Mathf.Clamp(v, -max, max);
        }

        private struct StrandRest
        {
            public Transform transform;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;
            public int index;
            public float phase;
            public bool isChain;
        }

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;

        private Transform hoopRoot;
        private Transform rimTransform;
        private Transform boardTransform;
        private Transform netRoot;
        private readonly List<StrandRest> strands = new List<StrandRest>(24);
        private readonly List<StrandRest> chainLinks = new List<StrandRest>(48);
        private readonly List<Transform> boardParts = new List<Transform>(8);
        private readonly List<Quaternion> boardRestRots = new List<Quaternion>(8);
        private readonly List<Vector3> boardRestPos = new List<Vector3>(8);
        private readonly List<Material> boardMats = new List<Material>(4);
        private readonly List<float> boardGlossRest = new List<float>(4);
        private readonly List<Color> boardEmissionRest = new List<Color>(4);

        private Quaternion rimRestRot = Quaternion.identity;
        private Vector3 rimRestPos = Vector3.zero;
        private bool bound;
        private bool ownsProxy;
        private GameObject proxyRoot;

        private Spring rimPitch = Spring.Create(10.5f, 0.25f);
        private Spring rimRoll = Spring.Create(12.0f, 0.18f);
        private Spring boardPitch = Spring.Create(6.2f, 0.29f);
        private Spring boardYaw = Spring.Create(7.3f, 0.29f);

        private float waveEnergy;
        private float waveSide;
        private float waveClock;
        private float reflectFlash;
        private float chainSwishEnergy;
        private bool chainMode;
        private WalkingCastleAtmosphereController castleAtmosphere;

        public bool IsBound => bound;
        public bool IsPaused => lastPaused;
        public int StrandCount => strands.Count;
        public int ChainLinkCount => chainLinks.Count;
        public float WaveEnergy => waveEnergy;
        public float RimPitchAngle => rimPitch.a;
        public float RimRollAngle => rimRoll.a;
        public float BoardPitchAngle => boardPitch.a;
        public float BoardYawAngle => boardYaw.a;
        public float ReflectFlash => reflectFlash;
        public float ChainSwishEnergy => chainSwishEnergy;
        public bool UsesChainMode => chainMode;
        public Transform BoundHoopRoot => hoopRoot;
        public Transform BoundRim => rimTransform;
        public Transform BoundBoard => boardTransform;
        public bool IsNoticeSubscribed => noticeSubscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<HoopNetSwishDynamicsController>() != null) return;
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver != null)
            {
                driver.gameObject.AddComponent<HoopNetSwishDynamicsController>();
                return;
            }
            var host = new GameObject("HoopNetSwishDynamicsController");
            DontDestroyOnLoad(host);
            host.AddComponent<HoopNetSwishDynamicsController>();
        }

        private void Awake()
        {
            ResolveDriver();
            TryAutoBind();
        }

        private void OnEnable()
        {
            ResolveDriver();
            TrySubscribe();
            TryAutoBind();
        }

        private void Start()
        {
            ResolveDriver();
            TrySubscribe();
            TryAutoBind();
            SyncPause();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            RestoreRestsImmediate();
            if (ownsProxy && proxyRoot != null)
                Destroy(proxyRoot);
        }

        private void LateUpdate()
        {
            if (liveDriver == null) ResolveDriver();
            TrySubscribe();
            SyncPause();
            if (!bound) TryAutoBind();
            if (lastPaused) return;
            Step(Time.deltaTime);
        }

        /// <summary>Editor / batch verifier pump (does not require PlayMode).</summary>
        public void StepTime(float dt)
        {
            if (dt <= 0f) return;
            Step(dt);
        }

        /// <summary>Bind an existing NearHoopAssembly (or any root that contains RimTorus / BackboardGlass / HoopNet).</summary>
        public bool BindHoopAssembly(Transform root, bool preferChain = false)
        {
            ClearBind(keepProxy: false);
            if (root == null) return false;
            hoopRoot = root;
            chainMode = preferChain;
            CollectParts(root);
            bound = rimTransform != null || strands.Count > 0 || chainLinks.Count > 0 || boardTransform != null;
            if (bound)
                CaptureRests();
            ResolveCastleAtmosphere();
            return bound;
        }

        /// <summary>Build a procedural hoop (+ optional iron-chain proxy) under <paramref name="parent"/> for verify captures.</summary>
        public Transform ForceBindForVerify(Transform parent, bool withCastleChain = false)
        {
            ClearBind(keepProxy: false);
            ownsProxy = true;
            proxyRoot = BuildProxyHoop(parent != null ? parent : transform, withCastleChain);
            chainMode = withCastleChain;
            hoopRoot = proxyRoot.transform;
            CollectParts(hoopRoot);
            CaptureRests();
            bound = true;
            if (withCastleChain)
            {
                // Lightweight castle atmosphere host so TriggerNetSwish path is exercised without dirty VenuePresetManager.
                var castleHost = new GameObject("GRK08_CastleAtmosphereProxy");
                castleHost.transform.SetParent(hoopRoot, false);
                // Plant named chain root so WalkingCastleAtmosphereController can capture it.
                Transform chain = hoopRoot.Find("rustedBasketChain");
                if (chain == null)
                {
                    foreach (Transform t in hoopRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.IndexOf("rustedBasketChain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            chain = t;
                            break;
                        }
                    }
                }
                castleAtmosphere = castleHost.AddComponent<WalkingCastleAtmosphereController>();
                castleAtmosphere.AttachToVenueRoot(hoopRoot.gameObject);
                castleAtmosphere.StartAtmosphere();
            }
            return hoopRoot;
        }

        public void TriggerSwish(float intensity = 1f, float side = 0f)
        {
            float a = Mathf.Clamp(intensity, 0.15f, 1.6f);
            waveEnergy = Mathf.Max(waveEnergy, a);
            waveSide = Mathf.Clamp(side, -1f, 1f);
            waveClock = 0f;
            // Soft rim settle on clean net (Web kick + light spring)
            rimPitch.v += 0.55f * a;
            rimPitch.ClampVel(6f);
            if (chainMode || chainLinks.Count > 0)
            {
                chainSwishEnergy = Mathf.Clamp(chainSwishEnergy + a, 0f, 1.6f);
                if (castleAtmosphere != null)
                    castleAtmosphere.TriggerNetSwish(a);
            }
        }

        public void TriggerBrick(float impulse = 2.8f, float side = 0.35f)
        {
            float J = Mathf.Clamp(impulse, 0.2f, 12f);
            float s = Mathf.Clamp(side, -1f, 1f);
            // Web indoor stiffness ~0.29, rim pitch lever ~0.56
            float stiff = 0.85f;
            rimPitch.v += J * stiff * 0.56f;
            rimRoll.v -= J * stiff * 0.37f * s;
            boardPitch.v -= J * stiff * 0.043f;
            boardYaw.v -= J * stiff * 0.08f * s;
            rimPitch.ClampVel(6f);
            rimRoll.ClampVel(6f);
            boardPitch.ClampVel(6f);
            boardYaw.ClampVel(6f);
            // Brick still kicks lower net a little (Web nudgeNet)
            waveEnergy = Mathf.Max(waveEnergy, Mathf.Clamp01(J * 0.18f));
            waveSide = s;
            reflectFlash = Mathf.Max(reflectFlash, 0.35f);
            if (chainMode || chainLinks.Count > 0)
            {
                chainSwishEnergy = Mathf.Clamp(chainSwishEnergy + J * 0.12f, 0f, 1.6f);
                if (castleAtmosphere != null)
                    castleAtmosphere.TriggerNetSwish(0.55f * J * 0.15f);
            }
        }

        public void TriggerBoardImpact(float impulse = 2.2f, float side = 0.4f)
        {
            float J = Mathf.Clamp(impulse, 0.2f, 12f);
            float s = Mathf.Clamp(side, -1f, 1f);
            float stiff = 0.85f;
            boardPitch.v += J * stiff * 0.20f;
            boardYaw.v -= J * stiff * 0.12f * s;
            rimPitch.v += J * stiff * 0.12f;
            boardPitch.ClampVel(6f);
            boardYaw.ClampVel(6f);
            rimPitch.ClampVel(6f);
            reflectFlash = Mathf.Max(reflectFlash, Mathf.Clamp01(0.55f + J * 0.12f));
            if (chainMode)
            {
                waveEnergy = Mathf.Max(waveEnergy, J * 0.08f);
                waveSide = s;
            }
        }

        public void ApplyMake(bool treatAsSwish = true, float side = 0f)
        {
            if (treatAsSwish) TriggerSwish(1.05f, side);
            else TriggerBrick(1.6f, side); // soft rim-make still has net wave via brick nudge
        }

        public void ApplyMiss(float side = 0.4f) => TriggerBrick(2.6f, side);

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            if (castleAtmosphere != null)
            {
                if (paused) castleAtmosphere.PauseAtmosphere();
                else castleAtmosphere.StartAtmosphere();
            }
        }

        public void ResetDynamics()
        {
            rimPitch.a = rimPitch.v = 0f;
            rimRoll.a = rimRoll.v = 0f;
            boardPitch.a = boardPitch.v = 0f;
            boardYaw.a = boardYaw.v = 0f;
            waveEnergy = 0f;
            waveSide = 0f;
            waveClock = 0f;
            reflectFlash = 0f;
            chainSwishEnergy = 0f;
            RestoreRestsImmediate();
        }

        public void SetChainMode(bool enabled) => chainMode = enabled;

        // ---------------- internals ----------------

        private void Step(float dt)
        {
            if (!bound || dt <= 0f) return;
            float safe = Mathf.Min(dt, 0.05f);
            float left = safe;
            while (left > 1e-6f)
            {
                float h = Mathf.Min(left, 1f / 240f);
                rimPitch.Step(h);
                rimRoll.Step(h);
                boardPitch.Step(h);
                boardYaw.Step(h);
                left -= h;
            }

            if (waveEnergy > 0.0005f)
            {
                waveClock += safe;
                waveEnergy = Mathf.Max(0f, waveEnergy - safe * 1.55f);
            }
            else
            {
                waveEnergy = 0f;
            }

            if (chainSwishEnergy > 0.0005f)
                chainSwishEnergy = Mathf.Max(0f, chainSwishEnergy - safe * 2.2f);
            else
                chainSwishEnergy = 0f;

            if (reflectFlash > 0f)
                reflectFlash = Mathf.Max(0f, reflectFlash - safe * 2.8f);

            ApplyRimBoardPose();
            ApplyNetWave();
            ApplyChainWave();
            ApplyBoardReflection();

            // Keep castle atmosphere clock advancing in editor verify (its Update only runs in play mode).
            if (castleAtmosphere != null && castleAtmosphere.IsRunning && !lastPaused)
                castleAtmosphere.StepTime(safe);
        }

        private void ApplyRimBoardPose()
        {
            float rp = Mathf.Clamp(rimPitch.a, -0.042f, 0.080f);
            float rr = Mathf.Clamp(rimRoll.a, -0.054f, 0.054f);
            if (rimTransform != null)
            {
                // Degrees for readable micro motion (Web uses radians on pivot).
                rimTransform.localRotation = rimRestRot * Quaternion.Euler(rp * Mathf.Rad2Deg, 0f, rr * Mathf.Rad2Deg);
                // Tiny tip of rim center toward court on heavy brick.
                rimTransform.localPosition = rimRestPos + new Vector3(rr * 0.02f, -Mathf.Max(0f, rp) * 0.035f, 0f);
            }

            float bp = Mathf.Clamp(boardPitch.a, -0.030f, 0.030f);
            float by = Mathf.Clamp(boardYaw.a, -0.025f, 0.025f);
            for (int i = 0; i < boardParts.Count; i++)
            {
                var t = boardParts[i];
                if (t == null) continue;
                t.localRotation = boardRestRots[i] * Quaternion.Euler(bp * Mathf.Rad2Deg, by * Mathf.Rad2Deg, 0f);
                // Micro translation shiver (cm-scale), matches Web "visual only" note.
                t.localPosition = boardRestPos[i] + new Vector3(by * 0.012f, bp * 0.008f, bp * 0.018f);
            }
        }

        private void ApplyNetWave()
        {
            // Traveling wave: top strands lag less, bottom billow — NOT whole HoopNet rigid rotation.
            float e = waveEnergy;
            for (int i = 0; i < strands.Count; i++)
            {
                var s = strands[i];
                if (s.transform == null) continue;
                float row = (s.index % 12) / 12f;
                // Treat index as column; depth factor grows toward bottom of stylized strand (scale.y proxy).
                float depth = 0.35f + 0.65f * Mathf.Clamp01(s.localScale.y / 0.30f);
                float phase = waveClock * 14f - depth * 2.6f + s.phase;
                float wave = Mathf.Sin(phase) * e * depth;
                float sideKick = waveSide * e * depth * 0.55f;
                // Outward drum + downward tug (Web kick: down + out)
                Vector3 outDir = new Vector3(Mathf.Cos(row * Mathf.PI * 2f), 0f, Mathf.Sin(row * Mathf.PI * 2f));
                Vector3 pos = s.localPosition
                              + outDir * (wave * 0.028f)
                              + Vector3.down * (Mathf.Abs(wave) * 0.022f)
                              + Vector3.right * (sideKick * 0.018f);
                Quaternion rot = s.localRotation
                                 * Quaternion.Euler(wave * 18f, sideKick * 10f, wave * 12f + sideKick * 8f);
                s.transform.localPosition = pos;
                s.transform.localRotation = rot;
                // Soft squash on peak wave
                float squash = 1f - Mathf.Abs(wave) * 0.08f;
                s.transform.localScale = new Vector3(s.localScale.x * (1f + Mathf.Abs(wave) * 0.12f),
                    s.localScale.y * squash, s.localScale.z * (1f + Mathf.Abs(wave) * 0.12f));
            }
        }

        private void ApplyChainWave()
        {
            float e = Mathf.Max(chainSwishEnergy, waveEnergy * (chainMode ? 1f : 0.35f));
            if (e <= 0.0005f && chainLinks.Count > 0)
            {
                // Settle chain links back when idle (wind left to WalkingCastleAtmosphereController).
                for (int i = 0; i < chainLinks.Count; i++)
                {
                    var c = chainLinks[i];
                    if (c.transform == null) continue;
                    c.transform.localPosition = Vector3.Lerp(c.transform.localPosition, c.localPosition, 0.35f);
                    c.transform.localRotation = Quaternion.Slerp(c.transform.localRotation, c.localRotation, 0.35f);
                }
                return;
            }

            for (int i = 0; i < chainLinks.Count; i++)
            {
                var c = chainLinks[i];
                if (c.transform == null) continue;
                float depth = (i % 8) / 7f;
                float phase = waveClock * 18f - depth * 3.1f + c.phase;
                float sway = Mathf.Sin(phase) * e * (0.35f + 0.65f * depth);
                float clink = Mathf.Sin(phase * 1.7f + 1.1f) * e * depth;
                // Metal chain: lateral sway + slight twist, heavier at bottom links.
                c.transform.localPosition = c.localPosition
                                            + new Vector3(sway * 0.022f, -Mathf.Abs(sway) * 0.012f, clink * 0.014f);
                c.transform.localRotation = c.localRotation
                                            * Quaternion.Euler(sway * 14f, clink * 10f, sway * 22f);
            }
        }

        private void ApplyBoardReflection()
        {
            if (boardMats.Count == 0) return;
            float flash = reflectFlash;
            // Also a tiny flash while board springs are alive.
            float springAlive = Mathf.Clamp01((Mathf.Abs(boardPitch.a) + Mathf.Abs(boardYaw.a)) * 40f);
            float k = Mathf.Max(flash, springAlive * 0.45f);
            for (int i = 0; i < boardMats.Count; i++)
            {
                var m = boardMats[i];
                if (m == null) continue;
                if (m.HasProperty("_Glossiness"))
                    m.SetFloat("_Glossiness", Mathf.Lerp(boardGlossRest[i], 0.92f, k));
                if (m.HasProperty("_Metallic"))
                    m.SetFloat("_Metallic", Mathf.Lerp(0.05f, 0.35f, k));
                if (m.HasProperty("_EmissionColor"))
                {
                    var rest = boardEmissionRest[i];
                    var lit = rest + new Color(0.18f, 0.22f, 0.28f, 0f) * k;
                    m.SetColor("_EmissionColor", lit);
                    if (k > 0.02f) m.EnableKeyword("_EMISSION");
                }
            }
        }

        private void CollectParts(Transform root)
        {
            strands.Clear();
            chainLinks.Clear();
            boardParts.Clear();
            boardMats.Clear();
            boardGlossRest.Clear();
            boardEmissionRest.Clear();
            rimTransform = null;
            boardTransform = null;
            netRoot = null;

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (rimTransform == null &&
                    (n.Equals("RimTorus", System.StringComparison.OrdinalIgnoreCase) ||
                     n.IndexOf("rimRing", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.Equals("Rim", System.StringComparison.OrdinalIgnoreCase)))
                {
                    rimTransform = t;
                }

                if (n.Equals("BackboardGlass", System.StringComparison.OrdinalIgnoreCase) ||
                    n.IndexOf("Backboard", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (boardTransform == null) boardTransform = t;
                    if (!boardParts.Contains(t)) boardParts.Add(t);
                    CacheBoardMaterial(t);
                }
                else if (n.StartsWith("Frame", System.StringComparison.OrdinalIgnoreCase) ||
                         n.StartsWith("Square", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (!boardParts.Contains(t)) boardParts.Add(t);
                }

                if (n.Equals("HoopNet", System.StringComparison.OrdinalIgnoreCase))
                    netRoot = t;

                if (n.StartsWith("NetStrand_", System.StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("NetStrand", System.StringComparison.OrdinalIgnoreCase))
                {
                    int idx = strands.Count;
                    int parsed;
                    int under = n.LastIndexOf('_');
                    if (under >= 0 && int.TryParse(n.Substring(under + 1), out parsed))
                        idx = parsed;
                    strands.Add(new StrandRest
                    {
                        transform = t,
                        localPosition = t.localPosition,
                        localRotation = t.localRotation,
                        localScale = t.localScale,
                        index = idx,
                        phase = idx * 0.37f,
                        isChain = false
                    });
                }

                bool isChainGroup = n.IndexOf("rustedBasketChain", System.StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("diamondRopeNet", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isChainLink = n.StartsWith("ChainLink_", System.StringComparison.OrdinalIgnoreCase);
                if (isChainGroup && t.childCount > 0)
                {
                    int li = 0;
                    foreach (Transform child in t)
                    {
                        chainLinks.Add(new StrandRest
                        {
                            transform = child,
                            localPosition = child.localPosition,
                            localRotation = child.localRotation,
                            localScale = child.localScale,
                            index = li,
                            phase = li * 0.41f + 0.2f,
                            isChain = true
                        });
                        li++;
                    }
                }
                else if (isChainLink)
                {
                    // Skip if already registered via parent chain group.
                    string pn = t.parent != null ? t.parent.name : string.Empty;
                    if (pn.IndexOf("rustedBasketChain", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || pn.IndexOf("diamondRopeNet", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    int li = chainLinks.Count;
                    chainLinks.Add(new StrandRest
                    {
                        transform = t,
                        localPosition = t.localPosition,
                        localRotation = t.localRotation,
                        localScale = t.localScale,
                        index = li,
                        phase = li * 0.41f,
                        isChain = true
                    });
                }
                else if (isChainGroup)
                {
                    int li = chainLinks.Count;
                    chainLinks.Add(new StrandRest
                    {
                        transform = t,
                        localPosition = t.localPosition,
                        localRotation = t.localRotation,
                        localScale = t.localScale,
                        index = li,
                        phase = li * 0.41f,
                        isChain = true
                    });
                }
            }

            if (netRoot == null && strands.Count > 0 && strands[0].transform != null)
                netRoot = strands[0].transform.parent;
        }

        private void CacheBoardMaterial(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;
            // Instance so we don't dirty shared glass mat assets.
            var mat = r.material;
            boardMats.Add(mat);
            float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.85f;
            boardGlossRest.Add(gloss);
            Color em = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
            boardEmissionRest.Add(em);
            if (mat.HasProperty("_EmissionColor"))
                mat.EnableKeyword("_EMISSION");
        }

        private void CaptureRests()
        {
            if (rimTransform != null)
            {
                rimRestRot = rimTransform.localRotation;
                rimRestPos = rimTransform.localPosition;
            }
            boardRestRots.Clear();
            boardRestPos.Clear();
            for (int i = 0; i < boardParts.Count; i++)
            {
                boardRestRots.Add(boardParts[i] != null ? boardParts[i].localRotation : Quaternion.identity);
                boardRestPos.Add(boardParts[i] != null ? boardParts[i].localPosition : Vector3.zero);
            }
            for (int i = 0; i < strands.Count; i++)
            {
                var s = strands[i];
                if (s.transform == null) continue;
                s.localPosition = s.transform.localPosition;
                s.localRotation = s.transform.localRotation;
                s.localScale = s.transform.localScale;
                strands[i] = s;
            }
            for (int i = 0; i < chainLinks.Count; i++)
            {
                var c = chainLinks[i];
                if (c.transform == null) continue;
                c.localPosition = c.transform.localPosition;
                c.localRotation = c.transform.localRotation;
                c.localScale = c.transform.localScale;
                chainLinks[i] = c;
            }
        }

        private void RestoreRestsImmediate()
        {
            if (rimTransform != null)
            {
                rimTransform.localRotation = rimRestRot;
                rimTransform.localPosition = rimRestPos;
            }
            for (int i = 0; i < boardParts.Count; i++)
            {
                if (boardParts[i] == null) continue;
                boardParts[i].localRotation = boardRestRots[i];
                boardParts[i].localPosition = boardRestPos[i];
            }
            for (int i = 0; i < strands.Count; i++)
            {
                var s = strands[i];
                if (s.transform == null) continue;
                s.transform.localPosition = s.localPosition;
                s.transform.localRotation = s.localRotation;
                s.transform.localScale = s.localScale;
            }
            for (int i = 0; i < chainLinks.Count; i++)
            {
                var c = chainLinks[i];
                if (c.transform == null) continue;
                c.transform.localPosition = c.localPosition;
                c.transform.localRotation = c.localRotation;
                c.transform.localScale = c.localScale;
            }
            for (int i = 0; i < boardMats.Count; i++)
            {
                var m = boardMats[i];
                if (m == null) continue;
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", boardGlossRest[i]);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", boardEmissionRest[i]);
            }
        }

        private void ClearBind(bool keepProxy)
        {
            RestoreRestsImmediate();
            bound = false;
            hoopRoot = null;
            rimTransform = null;
            boardTransform = null;
            netRoot = null;
            strands.Clear();
            chainLinks.Clear();
            boardParts.Clear();
            boardRestRots.Clear();
            boardRestPos.Clear();
            boardMats.Clear();
            boardGlossRest.Clear();
            boardEmissionRest.Clear();
            if (!keepProxy && ownsProxy && proxyRoot != null)
            {
                if (Application.isPlaying) Destroy(proxyRoot);
                else DestroyImmediate(proxyRoot);
                proxyRoot = null;
                ownsProxy = false;
                castleAtmosphere = null;
            }
        }

        private void TryAutoBind()
        {
            if (bound) return;
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop != null)
            {
                bool castle = false;
                var vpm = FindFirstObjectByType<VenuePresetManager>();
                if (vpm != null && vpm.ActiveVenue == VenuePresetKind.WalkingCastle)
                    castle = true;
                BindHoopAssembly(hoop.transform, castle);
            }
            ResolveCastleAtmosphere();
        }

        private void ResolveCastleAtmosphere()
        {
            if (castleAtmosphere == null)
                castleAtmosphere = FindFirstObjectByType<WalkingCastleAtmosphereController>();
        }

        private void ResolveDriver()
        {
            if (liveDriver == null)
                liveDriver = GetComponent<TrainingGymRackRushDriver>() ?? FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void TrySubscribe()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            if (subscribedSession != null && !ReferenceEquals(subscribedSession, liveDriver.Session))
                Unsubscribe();
            if (!noticeSubscribed)
            {
                liveDriver.Session.NoticePublished += HandleNotice;
                noticeSubscribed = true;
            }
            if (!snapshotSubscribed)
            {
                liveDriver.Session.SnapshotPublished += HandleSnapshot;
                snapshotSubscribed = true;
            }
            subscribedSession = liveDriver.Session;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null)
            {
                if (noticeSubscribed) subscribedSession.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) subscribedSession.SnapshotPublished -= HandleSnapshot;
            }
            else if (liveDriver != null && liveDriver.Session != null)
            {
                if (noticeSubscribed) liveDriver.Session.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) liveDriver.Session.SnapshotPublished -= HandleSnapshot;
            }
            noticeSubscribed = false;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0)
                    ResetDynamics();
                lastRunId = snapshot.runId;
            }
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (!bound) TryAutoBind();
            if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                float side = 0f;
                if (liveDriver != null && liveDriver.Session != null)
                {
                    var o = liveDriver.Session.CurrentShooterOrigin;
                    side = Mathf.Clamp((float)o.x / 0.30f, -1f, 1f); // PIT-03
                }
                if (made) ApplyMake(treatAsSwish: true, side: side);
                else ApplyMiss(side);
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ResetDynamics();
            }
        }

        private void SyncPause()
        {
            if (liveDriver == null) return;
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu; // PIT-02
            if (paused != lastPaused)
                SetPaused(paused);
        }

        private static GameObject BuildProxyHoop(Transform parent, bool withCastleChain)
        {
            Vector3 hc = TrainingGymConfig.HoopCenter;
            var hoop = new GameObject("NearHoopAssembly");
            hoop.transform.SetParent(parent, false);

            // Floor cue
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "GRK08_FloorCue";
            floor.transform.SetParent(hoop.transform, false);
            floor.transform.position = new Vector3(0f, 0.001f, hc.z + 4f);
            floor.transform.localScale = new Vector3(1.6f, 1f, 2.2f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.22f, 0.14f, 0.08f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            float bbZ = TrainingGymConfig.BoardZ;
            var glassMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            glassMat.color = new Color(0.72f, 0.86f, 0.95f, 0.35f);
            glassMat.SetFloat("_Glossiness", 0.88f);
            glassMat.SetFloat("_Metallic", 0.08f);
            glassMat.EnableKeyword("_EMISSION");
            glassMat.SetColor("_EmissionColor", new Color(0.02f, 0.03f, 0.04f));
            if (glassMat.HasProperty("_Mode"))
            {
                // Transparent-ish glass look when possible
                glassMat.SetFloat("_Mode", 3f);
                glassMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                glassMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                glassMat.SetInt("_ZWrite", 0);
                glassMat.DisableKeyword("_ALPHATEST_ON");
                glassMat.EnableKeyword("_ALPHABLEND_ON");
                glassMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                glassMat.renderQueue = 3000;
            }

            var steel = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            steel.color = new Color(0.18f, 0.19f, 0.21f);
            steel.SetFloat("_Metallic", 0.55f);
            steel.SetFloat("_Glossiness", 0.45f);

            var white = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            white.color = new Color(0.94f, 0.95f, 0.96f);

            CreateBox("BackboardGlass", hoop.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(1.83f, 1.07f, 0.04f), glassMat);
            CreateBox("FrameTop", hoop.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y + 0.54f, bbZ), new Vector3(1.88f, 0.05f, 0.06f), steel);
            CreateBox("FrameBottom", hoop.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y - 0.54f, bbZ), new Vector3(1.88f, 0.06f, 0.06f), steel);
            CreateBox("FrameLeft", hoop.transform, new Vector3(-0.92f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(0.05f, 1.07f, 0.06f), steel);
            CreateBox("FrameRight", hoop.transform, new Vector3(0.92f, TrainingGymConfig.BoardCenter.y, bbZ), new Vector3(0.05f, 1.07f, 0.06f), steel);
            float sqZ = bbZ + 0.025f;
            CreateBox("SquareTop", hoop.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y + 0.10f, sqZ), new Vector3(0.61f, 0.035f, 0.01f), white);
            CreateBox("SquareBottom", hoop.transform, new Vector3(0f, TrainingGymConfig.BoardCenter.y - 0.36f, sqZ), new Vector3(0.61f, 0.035f, 0.01f), white);
            CreateBox("SquareLeft", hoop.transform, new Vector3(-0.29f, TrainingGymConfig.BoardCenter.y - 0.13f, sqZ), new Vector3(0.035f, 0.46f, 0.01f), white);
            CreateBox("SquareRight", hoop.transform, new Vector3(0.29f, TrainingGymConfig.BoardCenter.y - 0.13f, sqZ), new Vector3(0.035f, 0.46f, 0.01f), white);

            // U-LOOK-01: proxy rim must use Web visual tube 0.0135 torus (not flat cylinder / physics 0.035).
            var rim = new GameObject("RimTorus");
            rim.transform.SetParent(hoop.transform, false);
            rim.transform.position = hc;
            rim.AddComponent<MeshFilter>().sharedMesh = HoopLookParity.SharedVisualRimMesh();
            var rimMr = rim.AddComponent<MeshRenderer>();
            rimMr.sharedMaterial = HoopLookParity.SharedRimMaterial();
            HoopLookParity.ApplyRimFinish(rimMr.sharedMaterial, withCastleChain ? VenuePresetKind.WalkingCastle : VenuePresetKind.Indoor);

            var netMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            if (withCastleChain)
            {
                netMat.color = new Color(0.42f, 0.30f, 0.22f);
                netMat.SetFloat("_Metallic", 0.55f);
                netMat.SetFloat("_Glossiness", 0.35f);
            }
            else
            {
                netMat.color = new Color(0.92f, 0.92f, 0.90f);
                netMat.SetFloat("_Metallic", 0.05f);
                netMat.SetFloat("_Glossiness", 0.25f);
            }

            var netRoot = new GameObject("HoopNet");
            netRoot.transform.SetParent(hoop.transform, false);
            netRoot.transform.position = hc;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * Mathf.PI * 2f / 12f;
                float topR = TrainingGymConfig.NetTopRadius;
                float botR = TrainingGymConfig.NetBottomRadius;
                Vector3 pTop = new Vector3(Mathf.Cos(ang) * topR, -0.02f, Mathf.Sin(ang) * topR);
                Vector3 pBot = new Vector3(Mathf.Cos(ang + 0.18f) * botR, -0.44f, Mathf.Sin(ang + 0.18f) * botR);
                var strand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                strand.name = $"NetStrand_{i}";
                strand.transform.SetParent(netRoot.transform, false);
                strand.transform.localPosition = (pTop + pBot) * 0.5f;
                float rope = TrainingGymConfig.NetRopeRadius * 2f;
                strand.transform.localScale = new Vector3(rope, Vector3.Distance(pTop, pBot) * 0.5f, rope);
                strand.transform.up = (pTop - pBot).normalized;
                Object.DestroyImmediate(strand.GetComponent<Collider>());
                strand.GetComponent<Renderer>().sharedMaterial = netMat;
            }

            if (withCastleChain)
            {
                var chainRoot = new GameObject("rustedBasketChain");
                chainRoot.transform.SetParent(hoop.transform, false);
                chainRoot.transform.position = hc;
                var chainMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                chainMat.color = new Color(0.45f, 0.28f, 0.16f);
                chainMat.SetFloat("_Metallic", 0.62f);
                chainMat.SetFloat("_Glossiness", 0.28f);
                // 12 columns × 5 links — readable iron-chain close-up without full Verlet.
                for (int col = 0; col < 12; col++)
                {
                    float ang = col * Mathf.PI * 2f / 12f;
                    for (int row = 0; row < 5; row++)
                    {
                        float t = row / 4f;
                        float rad = Mathf.Lerp(TrainingGymConfig.RimInnerRadius, 0.15f, Mathf.Pow(t, 0.85f));
                        var link = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        link.name = $"ChainLink_{col}_{row}";
                        link.transform.SetParent(chainRoot.transform, false);
                        link.transform.localPosition = new Vector3(
                            Mathf.Cos(ang + (row % 2) * 0.08f) * rad,
                            -0.04f - t * 0.42f,
                            Mathf.Sin(ang + (row % 2) * 0.08f) * rad);
                        link.transform.localScale = new Vector3(0.028f, 0.022f, 0.018f);
                        link.transform.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 25f + row * 8f);
                        Object.DestroyImmediate(link.GetComponent<Collider>());
                        link.GetComponent<Renderer>().sharedMaterial = chainMat;
                    }
                }
            }

            // Soft key light parented for batchmode readability
            var key = new GameObject("GRK08_KeyLight");
            key.transform.SetParent(hoop.transform, false);
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.intensity = 1.25f;
            key.transform.rotation = Quaternion.Euler(35f, -20f, 0f);

            var fill = new GameObject("GRK08_FillLight");
            fill.transform.SetParent(hoop.transform, false);
            var fillL = fill.AddComponent<Light>();
            fillL.type = LightType.Point;
            fillL.color = new Color(0.55f, 0.70f, 1f);
            fillL.intensity = 1.8f;
            fillL.range = 12f;
            fill.transform.position = hc + new Vector3(1.2f, 0.8f, 1.6f);

            return hoop;
        }

        private static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
