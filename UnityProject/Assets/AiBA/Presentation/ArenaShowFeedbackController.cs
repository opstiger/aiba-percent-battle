using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// NIGHT-01 · 1:1 NBA & Theater 90s Arena Live Show Feedback Controller:
    /// - Synchronized Arena Light Show (stage spotlight sweeps & intensity pulses)
    /// - Court Floor Streak Glow (additive hardwood halo under shooter/key that intensifies with streak)
    /// - LED Ribbons, Courtside Boards & VIP Concourse Suite Billboard Reactions (via MaterialPropertyBlock, 0 extra DrawCalls)
    /// - Clean Pause freeze and ResetOnSwitch() exact state restoration.
    /// </summary>
    public sealed class ArenaShowFeedbackController : MonoBehaviour
    {
        private struct ReactiveSurface
        {
            public Renderer renderer;
            public Color baseEmission;
            public Color baseColor;
            public float phase;
            public bool isVipOrSuite;
        }

        private readonly List<ReactiveSurface> reactiveSurfaces = new List<ReactiveSurface>(64);
        private readonly List<Light> arenaLights = new List<Light>(16);
        private readonly List<float> lightBaseIntensities = new List<float>(16);
        private MaterialPropertyBlock propBlock;

        private GameObject floorStreakGlowQuad;
        private Material floorStreakGlowMat;
        private Texture2D floorGlowTex;

        private float showTimer;
        private float showDuration;
        private float showIntensity;
        private bool isMissDip;
        private int currentStreak;
        private float elapsed;
        private bool isPaused;
        private bool isBound;

        public int ReactiveBillboardCount => reactiveSurfaces.Count;
        public int ReactiveLightCount => arenaLights.Count;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public void AttachToVenueRoot(GameObject venueRoot, bool isTheater)
        {
            ResetOnSwitch();
            reactiveSurfaces.Clear();
            arenaLights.Clear();
            lightBaseIntensities.Clear();
            isBound = false;
            if (venueRoot == null) return;

            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            int idx = 0;
            foreach (var r in venueRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                string lower = r.gameObject.name.ToLowerInvariant();
                if (lower.Contains("courtfloor") || lower.Contains("courtline") || lower.Contains("_baked")) continue;

                bool isBillboardOrVip =
                    lower.Contains("board") || lower.Contains("led") || lower.Contains("ribbon") ||
                    lower.Contains("suite") || lower.Contains("vip") || lower.Contains("concourse") ||
                    lower.Contains("lightbox") || lower.Contains("banner") || lower.Contains("clock") ||
                    lower.Contains("sign") || lower.Contains("beam") || lower.Contains("shaft");

                // Also catch unnamed emissive/bright LED strips in upper/mid arena tiers
                Material shared = r.sharedMaterial;
                bool hasEmission = shared != null && shared.HasProperty(EmissionColorId) &&
                                   shared.GetColor(EmissionColorId).maxColorComponent > 0.12f;

                if (!isBillboardOrVip && !hasEmission) continue;

                Color baseEm = (shared != null && shared.HasProperty(EmissionColorId)) ? shared.GetColor(EmissionColorId) : Color.black;
                Color baseCol = (shared != null && shared.HasProperty(ColorId)) ? shared.GetColor(ColorId) : Color.white;

                reactiveSurfaces.Add(new ReactiveSurface
                {
                    renderer = r,
                    baseEmission = baseEm,
                    baseColor = baseCol,
                    phase = idx * 0.43f,
                    isVipOrSuite = lower.Contains("suite") || lower.Contains("vip") || lower.Contains("concourse") || lower.Contains("lightbox")
                });
                idx++;
            }

            foreach (var l in venueRoot.GetComponentsInChildren<Light>(true))
            {
                if (l == null || !l.enabled) continue;
                arenaLights.Add(l);
                lightBaseIntensities.Add(l.intensity);
            }

            EnsureFloorStreakGlow(isTheater);
            isBound = true;
        }

        public void TriggerMake(int streak, Vector3 shooterWorldPos)
        {
            currentStreak = Mathf.Max(1, streak);
            isMissDip = false;
            showDuration = currentStreak >= 3 ? 2.8f : 1.9f;
            showTimer = showDuration;
            showIntensity = Mathf.Clamp(0.85f + (currentStreak - 1) * 0.25f, 0.85f, 1.85f);

            if (floorStreakGlowQuad != null)
            {
                floorStreakGlowQuad.SetActive(true);
                floorStreakGlowQuad.transform.position = new Vector3(shooterWorldPos.x, 0.022f, shooterWorldPos.z);
                float scale = 2.6f + Mathf.Min(currentStreak, 5) * 0.45f;
                floorStreakGlowQuad.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        public void TriggerMiss()
        {
            currentStreak = 0;
            isMissDip = true;
            showDuration = 0.85f;
            showTimer = showDuration;
            showIntensity = 0.5f;
            if (floorStreakGlowQuad != null) floorStreakGlowQuad.SetActive(false);
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
        }

        public void ResetOnSwitch()
        {
            showTimer = 0f;
            showDuration = 0f;
            showIntensity = 0f;
            isMissDip = false;
            currentStreak = 0;
            elapsed = 0f;
            isPaused = false;

            if (floorStreakGlowQuad != null) floorStreakGlowQuad.SetActive(false);

            for (int i = 0; i < reactiveSurfaces.Count; i++)
            {
                if (reactiveSurfaces[i].renderer != null)
                    reactiveSurfaces[i].renderer.SetPropertyBlock(null);
            }
            for (int i = 0; i < arenaLights.Count; i++)
            {
                if (arenaLights[i] != null && i < lightBaseIntensities.Count)
                    arenaLights[i].intensity = lightBaseIntensities[i];
            }
        }

        private void Update()
        {
            if (!isBound || isPaused) return;
            StepTime(Time.deltaTime);
        }

        public void StepTime(float dt)
        {
            if (!isBound || isPaused || dt <= 0f) return;
            elapsed += dt;
            if (showTimer > 0f) showTimer = Mathf.Max(0f, showTimer - dt);

            float norm = showDuration > 0f ? Mathf.Clamp01(showTimer / showDuration) : 0f;
            float env = norm * norm;

            // 1. Modulate LED Ribbons, Courtside Boards & VIP Suite Billboards
            Color accent = currentStreak >= 3
                ? new Color(1.0f, 0.62f, 0.16f) // Hot-streak golden flame
                : new Color(1.0f, 0.84f, 0.36f); // Classic gold arena flash

            for (int i = 0; i < reactiveSurfaces.Count; i++)
            {
                var surf = reactiveSurfaces[i];
                if (surf.renderer == null) continue;

                if (norm <= 0.001f)
                {
                    surf.renderer.SetPropertyBlock(null);
                    continue;
                }

                propBlock.Clear();
                if (isMissDip)
                {
                    float dip = 1f - env * 0.28f;
                    propBlock.SetColor(ColorId, surf.baseColor * dip);
                }
                else
                {
                    float strobe = 0.65f + 0.35f * Mathf.Sin(elapsed * 14f + surf.phase);
                    float boost = env * strobe * showIntensity * (surf.isVipOrSuite ? 1.35f : 1.0f);
                    propBlock.SetColor(EmissionColorId, surf.baseEmission + accent * (boost * 0.85f));
                    propBlock.SetColor(ColorId, Color.Lerp(surf.baseColor, accent, Mathf.Clamp01(boost * 0.35f)));
                }
                surf.renderer.SetPropertyBlock(propBlock);
            }

            // 2. Modulate Arena Stage Spotlights
            for (int i = 0; i < arenaLights.Count; i++)
            {
                if (arenaLights[i] == null || i >= lightBaseIntensities.Count) continue;
                float baseI = lightBaseIntensities[i];
                if (norm <= 0.001f)
                {
                    arenaLights[i].intensity = baseI;
                }
                else if (isMissDip)
                {
                    arenaLights[i].intensity = baseI * (1f - env * 0.14f);
                }
                else
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 11f + i * 0.9f);
                    arenaLights[i].intensity = baseI * (1f + env * pulse * 0.45f * showIntensity);
                }
            }

            // 3. Modulate Court Floor Streak Glow Ring
            if (floorStreakGlowQuad != null && floorStreakGlowMat != null)
            {
                bool activeGlow = !isMissDip && norm > 0.01f;
                floorStreakGlowQuad.SetActive(activeGlow);
                if (activeGlow)
                {
                    float alpha = Mathf.Clamp01(env * (0.42f + currentStreak * 0.10f));
                    Color c = accent;
                    c.a = alpha;
                    floorStreakGlowMat.SetColor(ColorId, c);
                }
            }
        }

        private void EnsureFloorStreakGlow(bool isTheater)
        {
            if (floorStreakGlowQuad != null) return;
            floorStreakGlowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorStreakGlowQuad.name = "ArenaFloorStreakGlow";
            floorStreakGlowQuad.transform.SetParent(transform, false);
            floorStreakGlowQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floorStreakGlowQuad.transform.position = new Vector3(0f, 0.022f, -0.05f);
            var col = floorStreakGlowQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            floorGlowTex = BuildRadialGlowTexture(128);
            Shader sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            floorStreakGlowMat = new Material(sh);
            floorStreakGlowMat.mainTexture = floorGlowTex;
            floorStreakGlowMat.color = isTheater ? new Color(1f, 0.72f, 0.24f, 0f) : new Color(1f, 0.85f, 0.25f, 0f);
            floorStreakGlowQuad.GetComponent<Renderer>().sharedMaterial = floorStreakGlowMat;
            floorStreakGlowQuad.SetActive(false);
        }

        private static Texture2D BuildRadialGlowTexture(int size)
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
                    // Crisp golden outer ring + warm soft center glow
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.14f, 2f));
                    float core = Mathf.Clamp01(1f - r * 1.15f) * 0.45f;
                    float a = Mathf.Clamp01(ring * 0.9f + core) * Mathf.Clamp01((1f - r) * 4f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            if (floorStreakGlowMat != null) Destroy(floorStreakGlowMat);
            if (floorGlowTex != null) Destroy(floorGlowTex);
        }
    }
}
