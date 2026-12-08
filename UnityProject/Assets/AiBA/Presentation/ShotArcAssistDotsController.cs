using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-16 sibling · Newbie / warmup shot-arc helper dots.
    /// Web: <c>src/vision.js</c> <c>aimArcLine</c> / <c>aimArcDots</c> / <c>aimTargetRing</c>
    /// (glowing beads along the predicted parabola + rim-height aim ring).
    /// Not owned by any prior Unity controller (PIT-04). Live face-aim yaw
    /// (<c>VISION.faceAim</c>) still belongs with the body-sense / TT vision stack;
    /// this exclusive visual can ForceShow for warmup/verify and stays dormant
    /// unless explicitly enabled — does not invent a second competing assist.
    /// Auto-mounts beside <see cref="ShotConfettiCannonController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShotArcAssistDotsController : MonoBehaviour
    {
        public const int ArcSegs = 20;
        public const float GravityY = 9.8f;

        private TrainingGymRackRushDriver liveDriver;
        private bool built;
        private bool verifyForcedActive;
        private bool visible;
        private bool lastPaused;
        private bool enabledForWarmup;

        private Transform fxRoot;
        private LineRenderer arcLine;
        private ParticleSystem dotsPs;
        private Material lineMat;
        private Material dotMat;
        private Material ringMat;
        private MeshRenderer ringMr;
        private Transform ringXf;
        private Texture2D softDotTex;

        private Vector3 startWorld = new Vector3(0f, 2.05f, -0.05f);
        private Vector3 landingWorld = TrainingGymConfig.HoopCenter;
        private float flightTime = 0.95f;
        private Color arcColor = new Color(0.32f, 0.95f, 1f, 0.9f);

        public bool IsBuilt => built;
        public bool IsVisible => visible;
        public bool IsPaused => lastPaused;
        public bool WarmupEnabled => enabledForWarmup;
        public int DotSegmentCount => ArcSegs;
        public Vector3 StartWorld => startWorld;
        public Vector3 LandingWorld => landingWorld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            try
            {
                var existing = FindFirstObjectByType<ShotArcAssistDotsController>();
                if (existing != null) return;
                var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
                if (driver == null) return;
                if (driver.GetComponent<ShotArcAssistDotsController>() == null)
                    driver.gameObject.AddComponent<ShotArcAssistDotsController>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK-16] ArcAssist AutoMount skipped: " + ex.Message);
            }
        }

        private void Awake()
        {
            ResolveDriver();
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            DestroyOwned(lineMat);
            DestroyOwned(dotMat);
            DestroyOwned(ringMat);
            DestroyOwned(softDotTex);
        }

        private void LateUpdate()
        {
            if (verifyForcedActive) return;
            ResolveDriver();
            SyncPause();
            if (lastPaused) return;
            if (!enabledForWarmup)
            {
                if (visible) HideArc();
                return;
            }
            RefreshFromShooter();
            ShowArc(startWorld, landingWorld, flightTime);
        }

        public void ForceActivateForVerify(Camera cam = null)
        {
            verifyForcedActive = true;
            EnsureBuilt();
            enabledForWarmup = true;
            lastPaused = false;
        }

        public void SetWarmupEnabled(bool on)
        {
            enabledForWarmup = on;
            if (!on) HideArc();
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
            if (dotsPs == null) return;
            if (paused) dotsPs.Pause(true);
            else if (visible) dotsPs.Play(true);
        }

        public void HideArc()
        {
            visible = false;
            if (arcLine != null) arcLine.enabled = false;
            if (ringMr != null) ringMr.enabled = false;
            if (dotsPs != null)
            {
                dotsPs.Clear(true);
                dotsPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void ShowArc(Vector3 start, Vector3 landing, float tf)
        {
            EnsureBuilt();
            startWorld = start;
            landingWorld = landing;
            flightTime = Mathf.Max(0.35f, tf);
            visible = true;

            float tfSafe = flightTime;
            Vector3 vel = new Vector3(
                (landing.x - start.x) / tfSafe,
                (landing.y - start.y) / tfSafe + 0.5f * GravityY * tfSafe,
                (landing.z - start.z) / tfSafe);

            if (arcLine != null)
            {
                arcLine.positionCount = ArcSegs;
                for (int i = 0; i < ArcSegs; i++)
                {
                    float t = tfSafe * (0.05f + (i / (float)ArcSegs) * 0.90f);
                    Vector3 p = start + vel * t + Vector3.up * (-0.5f * GravityY * t * t);
                    arcLine.SetPosition(i, p);
                }
                arcLine.startColor = new Color(arcColor.r, arcColor.g, arcColor.b, 0.38f);
                arcLine.endColor = new Color(arcColor.r, arcColor.g, arcColor.b, 0.55f);
                arcLine.enabled = true;
            }

            if (dotsPs != null)
            {
                dotsPs.Clear(true);
                var emit = new ParticleSystem.EmitParams();
                for (int i = 0; i < ArcSegs; i++)
                {
                    float t = tfSafe * (0.05f + (i / (float)ArcSegs) * 0.90f);
                    Vector3 p = start + vel * t + Vector3.up * (-0.5f * GravityY * t * t);
                    emit.position = p;
                    emit.startSize = Mathf.Lerp(0.07f, 0.12f, i / (float)(ArcSegs - 1));
                    emit.startLifetime = 0.35f;
                    // PIT-01 Color32
                    emit.startColor = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(arcColor.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(arcColor.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(arcColor.b) * 255f),
                        (byte)230);
                    dotsPs.Emit(emit, 1);
                }
                if (!lastPaused) dotsPs.Play(true);
            }

            if (ringXf != null && ringMr != null)
            {
                ringXf.position = new Vector3(landing.x, landing.y, landing.z);
                ringMr.enabled = true;
                SetMatColor(ringMat, new Color(arcColor.r, arcColor.g, arcColor.b, 0.85f));
            }
        }

        public void StepTime(float dt)
        {
            // Arc is kinematic preview — no continuous sim beyond pause hold.
            if (lastPaused) return;
        }

        private void RefreshFromShooter()
        {
            landingWorld = TrainingGymConfig.HoopCenter;
            startWorld = new Vector3(0f, 2.05f, -0.05f);
            if (liveDriver != null && liveDriver.Session != null)
            {
                try
                {
                    var o = liveDriver.Session.CurrentShooterOrigin;
                    startWorld = new Vector3((float)o.x, 2.05f, (float)o.z);
                }
                catch { /* keep default */ }
            }
            float dx = landingWorld.x - startWorld.x;
            float dz = landingWorld.z - startWorld.z;
            float dist = Mathf.Max(0.5f, Mathf.Sqrt(dx * dx + dz * dz));
            flightTime = 0.78f + dist * 0.062f;
        }

        private void EnsureBuilt()
        {
            if (built) return;

            fxRoot = new GameObject("GRK16_ShotArcAssist").transform;
            fxRoot.SetParent(transform, false);

            softDotTex = BuildSoftDot(64);

            Shader sh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Unlit/Color");
            lineMat = new Material(sh) { name = "GRK16_ArcLine" };
            ParticleSoftTextureUtil.BindSoftAdditive(lineMat, softDotTex);
            SetMatColor(lineMat, new Color(0.61f, 0.91f, 1f, 0.4f));

            var lineGo = new GameObject("VisionAimArc");
            lineGo.transform.SetParent(fxRoot, false);
            arcLine = lineGo.AddComponent<LineRenderer>();
            arcLine.sharedMaterial = lineMat;
            arcLine.widthMultiplier = 0.035f;
            arcLine.positionCount = ArcSegs;
            arcLine.useWorldSpace = true;
            arcLine.shadowCastingMode = ShadowCastingMode.Off;
            arcLine.receiveShadows = false;
            arcLine.enabled = false;
            arcLine.numCapVertices = 2;
            arcLine.textureMode = LineTextureMode.Stretch;

            var dotsGo = new GameObject("VisionAimDots");
            dotsGo.transform.SetParent(fxRoot, false);
            dotsPs = dotsGo.AddComponent<ParticleSystem>();
            var main = dotsPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.4f;
            main.maxParticles = ArcSegs + 4;
            main.gravityModifier = 0f;
            var emission = dotsPs.emission;
            emission.enabled = false;
            var ren = dotsPs.GetComponent<ParticleSystemRenderer>();
            dotMat = new Material(sh) { name = "GRK16_ArcDots", mainTexture = softDotTex };
            ParticleSoftTextureUtil.BindSoftAdditive(dotMat, softDotTex);
            ren.sharedMaterial = dotMat;
            ren.renderMode = ParticleSystemRenderMode.Billboard;

            ringMat = new Material(sh) { name = "GRK16_AimRing" };
            SetMatColor(ringMat, new Color(0.32f, 0.95f, 1f, 0.85f));
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "VisionAimRing";
            ringGo.transform.SetParent(fxRoot, false);
            DestroyCollider(ringGo);
            ringXf = ringGo.transform;
            ringXf.localScale = new Vector3(0.48f, 0.01f, 0.48f);
            ringMr = ringGo.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = ringMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ringMr.enabled = false;

            built = true;
        }

        private static Texture2D BuildSoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "GRK16_SoftDot";
            float cx = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx;
                float dy = (y - cx) / cx;
                float r2 = dx * dx + dy * dy;
                float g = Mathf.Exp(-r2 * 4.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, g));
            }
            tex.Apply(false, true);
            return tex;
        }

        private void ResolveDriver()
        {
            if (liveDriver != null) return;
            liveDriver = GetComponent<TrainingGymRackRushDriver>();
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void SyncPause()
        {
            if (liveDriver == null) return;
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused) SetPaused(paused);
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

        private static void SetMatColor(Material mat, Color c)
        {
            if (mat == null) return;
            mat.color = c;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
