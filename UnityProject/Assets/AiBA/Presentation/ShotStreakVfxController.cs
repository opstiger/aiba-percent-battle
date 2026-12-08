using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// NIGHT-05 · 1:1 port of Web hot-streak pentagram / 5-pointed star rainbow-flame easter egg & swish burst
    /// (src/rendering/effects.js + src/presentation/motion-show.js).
    /// Zero-GC pooled particle bursts at rim (0, 3.05, -8.00) on makes/streaks, with clean pause & venue-switch reset.
    /// </summary>
    public sealed class ShotStreakVfxController : MonoBehaviour
    {
        private ParticleSystem starBurstPs;
        private ParticleSystem flameHaloPs;
        private Texture2D starTex;
        private Material starMat;
        private Material flameMat;
        private bool built;

        private static readonly Color[] RainbowFlameColors =
        {
            new Color(1.00f, 0.25f, 0.18f, 1f), // Crimson Flame
            new Color(1.00f, 0.65f, 0.12f, 1f), // Solar Gold
            new Color(0.98f, 0.96f, 0.28f, 1f), // Star Yellow
            new Color(0.22f, 0.96f, 0.56f, 1f), // Emerald Spark
            new Color(0.24f, 0.78f, 1.00f, 1f), // Cyan Plasma
            new Color(0.86f, 0.34f, 1.00f, 1f)  // Violet Fire
        };

        public void TriggerMakeBurst(Vector3 rimWorldPos, int streak, bool isSwish)
        {
            EnsureBuilt();
            transform.position = rimWorldPos;

            // Regular make: warm golden spark burst; Streak >= 2: flaming rim; Streak >= 3: Pentagram Rainbow-Flame Easter Egg!
            int starCount = streak >= 3 ? 36 : (streak == 2 ? 18 : 8);
            int flameCount = streak >= 3 ? 52 : (streak == 2 ? 28 : 12);

            for (int i = 0; i < starCount; i++)
            {
                // Arrange initial velocities along a 5-pointed star (pentagram) pattern for streak >= 3!
                float angle = (i / (float)starCount) * Mathf.PI * 2f;
                float starSpike = streak >= 3 ? (0.55f + 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2.5f)), 1.5f)) : 1f;
                float speed = (1.6f + (streak >= 3 ? 1.8f : 0.7f)) * starSpike;

                var ep = new ParticleSystem.EmitParams
                {
                    position = rimWorldPos + new Vector3(Mathf.Cos(angle) * 0.24f, 0.04f, Mathf.Sin(angle) * 0.24f),
                    velocity = new Vector3(Mathf.Cos(angle) * speed, 1.2f + starSpike * 1.6f, Mathf.Sin(angle) * speed * 0.5f),
                    startSize = streak >= 3 ? Random.Range(0.24f, 0.44f) : Random.Range(0.14f, 0.24f),
                    startLifetime = streak >= 3 ? Random.Range(0.75f, 1.25f) : Random.Range(0.45f, 0.75f),
                    startColor = streak >= 3
                        ? RainbowFlameColors[i % RainbowFlameColors.Length]
                        : (isSwish ? new Color(1.0f, 0.84f, 0.26f, 1f) : new Color(1.0f, 0.58f, 0.18f, 1f)),
                    rotation = Random.Range(0f, 360f),
                    angularVelocity = Random.Range(-220f, 220f)
                };
                starBurstPs.Emit(ep, 1);
            }

            for (int i = 0; i < flameCount; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(0.10f, 0.30f);
                Color col = streak >= 3
                    ? RainbowFlameColors[i % RainbowFlameColors.Length]
                    : new Color(1.0f, Random.Range(0.45f, 0.82f), 0.15f, 0.9f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = rimWorldPos + new Vector3(Mathf.Cos(a) * r, Random.Range(-0.10f, 0.10f), Mathf.Sin(a) * r),
                    velocity = new Vector3(Mathf.Cos(a) * 0.8f, Random.Range(1.4f, 3.2f), Mathf.Sin(a) * 0.8f),
                    startSize = Random.Range(0.18f, 0.38f),
                    startLifetime = Random.Range(0.40f, 0.85f),
                    startColor = col
                };
                flameHaloPs.Emit(ep, 1);
            }
        }

        public void SetPaused(bool paused)
        {
            if (!built) return;
            if (paused)
            {
                starBurstPs.Pause(true);
                flameHaloPs.Pause(true);
            }
            else
            {
                starBurstPs.Play(true);
                flameHaloPs.Play(true);
            }
        }

        public void ResetOnSwitch()
        {
            if (!built) return;
            starBurstPs.Clear(true);
            flameHaloPs.Clear(true);
        }

        private void EnsureBuilt()
        {
            if (built) return;
            starTex = BuildFivePointedStarTexture(64);
            Shader addSh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            starMat = new Material(addSh) { mainTexture = starTex };
            ParticleSoftTextureUtil.BindSoftAdditive(starMat, starTex);
            // Soft radial feather — untextured Additive defaults to hard white square plates above the rim.
            flameMat = new Material(addSh);
            ParticleSoftTextureUtil.BindSoftAdditive(flameMat);

            starBurstPs = CreateEmitter("PentagramStarEmitter", starMat, 0.55f);
            flameHaloPs = CreateEmitter("RainbowFlameEmitter", flameMat, -0.35f);
            built = true;
        }

        private ParticleSystem CreateEmitter(string goName, Material mat, float gravityMod)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravityMod;
            main.maxParticles = 256;
            var emission = ps.emission;
            emission.enabled = false;
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.15f, 1f, 0f));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static Texture2D BuildFivePointedStarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dy = (y - half + 0.5f) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    // Sharp 5-pointed star polar envelope
                    float starEdge = 0.42f + 0.52f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * 2.5f)), 2.2f);
                    float starMask = Mathf.Clamp01((starEdge - r) * 10f);
                    float glow = Mathf.Exp(-r * r * 4.5f) * 0.65f;
                    float a = Mathf.Clamp01(starMask + glow);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            if (starMat != null) Destroy(starMat);
            if (flameMat != null) Destroy(flameMat);
            if (starTex != null) Destroy(starTex);
        }
    }
}
