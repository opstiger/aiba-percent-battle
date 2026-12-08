using System;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-04 · Flying-ball rainbow fire trail when streak &gt;= 3.
    /// Ring-buffer emit / update math is 1:1 with <c>src/rendering/effects.js</c>
    /// <c>emitFire</c> / <c>updFire</c> (fireN=90, life=0.5, rise=0.7, jitter±0.05, size≈0.22).
    /// Visual color / hot-hand thickening also maps the live runtime replacement in
    /// <c>src/rendering/comet-trail.js</c> + <c>src/hot-hand.js</c> (honest gaps in the mapping report).
    /// Does not touch ShotStreakVfxController / IndoorArenaAtmosphere — AGY wires this.
    /// </summary>
    public sealed class BallStreakTrailController : MonoBehaviour
    {
        public const int FireN = 90;
        public const float FireLife = 0.5f;
        public const float RiseSpeed = 0.7f;
        public const float EmitJitter = 0.05f;
        public const float PointSize = 0.22f;
        public const int StreakGate = 3;

        /// <summary>Web hot-hand.js levelFor: streak&gt;=8→3, &gt;=5→2, &gt;=3→1, else 0.</summary>
        public static int HotLevelForStreak(int streak)
        {
            if (streak >= 8) return 3;
            if (streak >= 5) return 2;
            if (streak >= 3) return 1;
            return 0;
        }

        private static readonly Color BaseFireOrange = new Color(1f, 123f / 255f, 28f / 255f, 0.9f); // 0xff7b1c

        private static readonly Color[] RainbowFlameColors =
        {
            new Color(1.00f, 0.94f, 0.76f, 1f), // white-hot core (comet ramp c0)
            new Color(1.00f, 0.76f, 0.34f, 1f), // gold
            new Color(1.00f, 0.48f, 0.22f, 1f), // orange
            new Color(0.96f, 0.32f, 0.58f, 1f), // rose
            new Color(0.48f, 0.42f, 1.00f, 1f), // violet
            new Color(0.22f, 0.96f, 0.56f, 1f), // emerald spark (AGY rim palette bridge)
            new Color(0.24f, 0.78f, 1.00f, 1f)  // cyan plasma
        };

        private Transform ball;
        private int streak;
        private bool paused;
        private bool built;

        private ParticleSystem firePs;
        private ParticleSystem starPs;
        private Material fireMat;
        private Material starMat;
        private Texture2D starTex;

        // effects.js ring buffer (CPU truth; ParticleSystem is the renderer)
        private readonly Vector3[] firePos = new Vector3[FireN];
        private readonly float[] fireLife = new float[FireN];
        private int fireIdx;
        private int emitColorTick;

        private Vector3 lastBallPos;
        private bool hasLastBallPos;
        private float starAcc;

        public int CurrentStreak => streak;
        public bool IsTrailActive => !paused && streak >= StreakGate && ball != null;
        public int HotLevel => HotLevelForStreak(streak);
        public int AliveFireCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < FireN; i++) if (fireLife[i] > 0f) n++;
                return n;
            }
        }

        public void AttachToBall(Transform ballTransform)
        {
            EnsureBuilt();
            ball = ballTransform;
            hasLastBallPos = false;
            starAcc = 0f;
            if (ball != null)
            {
                lastBallPos = ball.position;
                hasLastBallPos = true;
            }
        }

        public void SetStreak(int nextStreak)
        {
            EnsureBuilt();
            streak = Mathf.Max(0, nextStreak);
            if (streak < StreakGate)
            {
                // Mirror miss / cool-down: stop feeding the ring; leftover sparks burn out via updFire.
                starAcc = 0f;
            }
        }

        public void SetPaused(bool isPaused)
        {
            EnsureBuilt();
            paused = isPaused;
            if (firePs == null) return;
            if (paused)
            {
                firePs.Pause(true);
                starPs.Pause(true);
            }
            else
            {
                firePs.Play(true);
                starPs.Play(true);
            }
        }

        public void ResetOnSwitch()
        {
            EnsureBuilt();
            ball = null;
            streak = 0;
            paused = false;
            hasLastBallPos = false;
            starAcc = 0f;
            fireIdx = 0;
            for (int i = 0; i < FireN; i++)
            {
                fireLife[i] = 0f;
                firePos[i] = new Vector3(0f, -99f, 0f);
            }
            if (firePs != null) firePs.Clear(true);
            if (starPs != null) starPs.Clear(true);
        }

        /// <summary>
        /// effects.js emitFire(p): write ring slot with ±0.05 jitter and life=0.5.
        /// Public for verifier / AGY one-shot tests.
        /// </summary>
        public void EmitFire(Vector3 p)
        {
            EnsureBuilt();
            firePos[fireIdx] = p + new Vector3(
                UnityEngine.Random.Range(-EmitJitter, EmitJitter),
                UnityEngine.Random.Range(-EmitJitter, EmitJitter),
                UnityEngine.Random.Range(-EmitJitter, EmitJitter));
            fireLife[fireIdx] = FireLife;
            fireIdx = (fireIdx + 1) % FireN;
            EmitVisualSpark(firePos[(fireIdx + FireN - 1) % FireN]);
        }

        /// <summary>Editor/batch capture helper: advance ParticleSystem so Camera.Render sees sparks.</summary>
        public void EditorCapturePump(float seconds = 0.35f)
        {
            EnsureBuilt();
            float s = Mathf.Max(0.02f, seconds);
            if (firePs != null)
            {
                firePs.Simulate(s, true, false);
                firePs.Play(true);
            }
            if (starPs != null)
            {
                starPs.Simulate(s, true, false);
                starPs.Play(true);
            }
        }

        private void LateUpdate()
        {
            if (!built || paused) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (IsTrailActive)
            {
                Vector3 p = ball.position;
                // Primary emit at ball centre (shots.js → emitFire(b.mesh.position) while flying).
                EmitFire(p);

                // hot-hand.js patchFire: level&gt;1 adds (level-1) extra jittered emits.
                int level = HotLevel;
                for (int i = 1; i < level; i++)
                {
                    Vector3 q = p;
                    float jx = 0.08f + 0.04f * i;
                    float jy = 0.05f + 0.03f * i;
                    float jz = 0.08f + 0.04f * i;
                    q.x += (UnityEngine.Random.value - 0.5f) * jx;
                    q.y += (UnityEngine.Random.value - 0.5f) * jy;
                    q.z += (UnityEngine.Random.value - 0.5f) * jz;
                    EmitFire(q);
                }

                // comet-trail.js sparse star sprinkle along motion (visual layer; documented gap if omitted).
                if (hasLastBallPos)
                {
                    Vector3 v = (p - lastBallPos) / Mathf.Max(dt, 1e-4f);
                    starAcc += 0.42f + 0.14f * level;
                    if (starAcc >= 1f)
                    {
                        starAcc -= 1f;
                        EmitStar(p, v, level);
                    }
                }
                lastBallPos = p;
                hasLastBallPos = true;
            }
            else
            {
                hasLastBallPos = ball != null;
                if (ball != null) lastBallPos = ball.position;
            }

            UpdFire(dt);
        }

        /// <summary>effects.js updFire(dt): life -= dt; y += dt*0.7; dead → y=-99.</summary>
        private void UpdFire(float dt)
        {
            bool alive = false;
            for (int i = 0; i < FireN; i++)
            {
                if (fireLife[i] <= 0f) continue;
                alive = true;
                fireLife[i] -= dt;
                firePos[i] = new Vector3(firePos[i].x, firePos[i].y + dt * RiseSpeed, firePos[i].z);
                if (fireLife[i] <= 0f)
                    firePos[i] = new Vector3(firePos[i].x, -99f, firePos[i].z);
            }
            // ParticleSystem handles its own lifetime; CPU ring stays for AliveFireCount / parity checks.
            if (!alive && firePs != null && firePs.particleCount == 0)
            {
                // idle
            }
        }

        private void EmitVisualSpark(Vector3 worldPos)
        {
            if (firePs == null) return;
            Color col = streak >= StreakGate
                ? RainbowFlameColors[emitColorTick++ % RainbowFlameColors.Length]
                : BaseFireOrange;
            // ON FIRE (hot level 3 / streak&gt;=8): push rainbow harder (comet-trail uRainbow=1).
            if (HotLevel >= 3)
            {
                float pulse = 0.55f + 0.45f * Mathf.Cos(Time.time * 5.65f + emitColorTick * 0.37f);
                col = Color.Lerp(col, RainbowFlameColors[(emitColorTick * 3) % RainbowFlameColors.Length], 0.65f);
                col *= pulse;
                col.a = 0.95f;
            }

            var ep = new ParticleSystem.EmitParams
            {
                position = worldPos,
                velocity = new Vector3(0f, RiseSpeed, 0f),
                startSize = PointSize * (1f + 0.12f * HotLevel),
                startLifetime = FireLife,
                startColor = col
            };
            firePs.Emit(ep, 1);
        }

        private void EmitStar(Vector3 p, Vector3 v, int lvl)
        {
            if (starPs == null) return;
            float spread = 0.26f;
            Vector3 pos = p + new Vector3(
                (UnityEngine.Random.value - 0.5f) * spread,
                (UnityEngine.Random.value - 0.5f) * spread,
                (UnityEngine.Random.value - 0.5f) * spread);
            Vector3 vel = new Vector3(
                -v.x * 0.08f + (UnityEngine.Random.value - 0.5f) * 0.95f,
                -v.y * 0.08f + (UnityEngine.Random.value - 0.5f) * 0.85f + 0.18f,
                -v.z * 0.08f + (UnityEngine.Random.value - 0.5f) * 0.95f);
            Color[] palette =
            {
                new Color(1f, 0.86f, 0.38f),
                new Color(1f, 0.98f, 0.9f),
                new Color(0.52f, 0.9f, 1f),
                new Color(1f, 0.58f, 0.8f),
                new Color(0.75f, 0.65f, 1f),
                new Color(1f, 0.7f, 0.32f)
            };
            int maxC = lvl >= 2 ? palette.Length : 4;
            Color c = palette[UnityEngine.Random.Range(0, maxC)];
            float tier = UnityEngine.Random.value;
            float baseSize = tier < 0.55f
                ? 0.11f + UnityEngine.Random.value * 0.05f
                : (tier < 0.88f ? 0.17f + UnityEngine.Random.value * 0.06f : 0.25f + UnityEngine.Random.value * 0.07f);
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startSize = baseSize * (1f + 0.1f * lvl),
                startLifetime = 0.55f + UnityEngine.Random.value * 0.45f,
                startColor = c,
                rotation = UnityEngine.Random.Range(0f, 360f),
                angularVelocity = UnityEngine.Random.Range(-180f, 180f)
            };
            starPs.Emit(ep, 1);
        }

        private void EnsureBuilt()
        {
            if (built) return;
            for (int i = 0; i < FireN; i++)
            {
                fireLife[i] = 0f;
                firePos[i] = new Vector3(0f, -99f, 0f);
            }

            Shader addSh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            fireMat = new Material(addSh);
            ParticleSoftTextureUtil.BindSoftAdditive(fireMat);
            starTex = BuildFourPointStarTexture(48);
            starMat = new Material(addSh) { mainTexture = starTex };
            ParticleSoftTextureUtil.BindSoftAdditive(starMat, starTex);

            firePs = CreateEmitter("BallFireTrailEmitter", fireMat, gravityMod: 0f, maxParticles: FireN * 4);
            starPs = CreateEmitter("BallTrailStarEmitter", starMat, gravityMod: 0.15f, maxParticles: 160);
            built = true;
        }

        private ParticleSystem CreateEmitter(string goName, Material mat, float gravityMod, int maxParticles)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startSpeed = 0f;
            main.gravityModifier = gravityMod;
            main.startLifetime = FireLife;
            main.startSize = PointSize;
            var emission = ps.emission;
            emission.enabled = false;
            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(g);
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.1f, 1f, 0.05f));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Clear(true);
            return ps;
        }

        private static Texture2D BuildFourPointStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    // Soft 4-point star (comet-trail "四角星")
                    float starEdge = 0.38f + 0.55f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 2f)), 2.4f);
                    float starMask = Mathf.Clamp01((starEdge - r) * 12f);
                    float glow = Mathf.Exp(-r * r * 5f) * 0.55f;
                    float a = Mathf.Clamp01(starMask + glow);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private void OnDestroy()
        {
            if (fireMat != null) Destroy(fireMat);
            if (starMat != null) Destroy(starMat);
            if (starTex != null) Destroy(starTex);
        }
    }
}
