using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Wave 1 P0 · Shared radial-feathered Alpha textures for particle / glow billboards.
    /// DEVELOPMENT rule: never ship untextured Additive/Alpha particle quads (hard square plates).
    /// Prefer <see cref="SharedRadial64"/> for billboard particles; own a copy only when you must Destroy it.
    /// </summary>
    public static class ParticleSoftTextureUtil
    {
        private static Texture2D sharedRadial64;
        private static Texture2D sharedSoftRect64;
        private static Shader cachedAdditive;

        /// <summary>64² white RGB, radial Gaussian Alpha. Shared; do not Destroy.</summary>
        public static Texture2D SharedRadial64
        {
            get
            {
                if (sharedRadial64 == null)
                {
                    sharedRadial64 = BuildRadialFeatherAlpha(64, 4.8f);
                    sharedRadial64.name = "AiBA_SharedRadialFeather64";
                    sharedRadial64.hideFlags = HideFlags.HideAndDontSave;
                }
                return sharedRadial64;
            }
        }

        /// <summary>Soft rounded-rect Alpha for confetti ribbons / tumbling chips.</summary>
        public static Texture2D SharedSoftRect64
        {
            get
            {
                if (sharedSoftRect64 == null)
                {
                    sharedSoftRect64 = BuildSoftRectAlpha(64, 0.18f);
                    sharedSoftRect64.name = "AiBA_SharedSoftRect64";
                    sharedSoftRect64.hideFlags = HideFlags.HideAndDontSave;
                }
                return sharedSoftRect64;
            }
        }

        /// <summary>
        /// Build 41 simulator evidence (/private/tmp/aiba-wave1-merged-41): bright magenta (#E700E0)
        /// square plates. The built-in particle shaders and URP particle shaders are not shipped in the
        /// iOS player, so prefer the Resources-packaged AiBA/ParticleSoftAdditive (always included),
        /// then the packaged AiBA/AdditiveGlow, then shipped Sprites/Default. Built-in particle
        /// shaders are kept only as last-resort Editor fallbacks.
        /// </summary>
        public static Shader ResolveAdditiveParticleShader()
        {
            if (cachedAdditive != null) return cachedAdditive;
            cachedAdditive = Resources.Load<Shader>("AiBA/Shaders/AiBAParticleSoftAdditive")
                             ?? Shader.Find("AiBA/ParticleSoftAdditive")
                             ?? Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                             ?? Shader.Find("AiBA/AdditiveGlow")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Legacy Shaders/Particles/Additive")
                             ?? Shader.Find("Particles/Standard Unlit");
            return cachedAdditive;
        }

        /// <summary>
        /// Bind radial feather + Additive particle shader on a material.
        /// Sets mainTexture / _MainTex / _TintColor-friendly white so particle vertex color drives hue.
        /// </summary>
        public static void BindSoftAdditive(Material mat, Texture2D tex = null)
        {
            if (mat == null) return;
            var t = tex != null ? tex : SharedRadial64;
            mat.mainTexture = t;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", t);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        }

        public static Texture2D BuildRadialFeatherAlpha(int size, float falloff = 4.8f)
        {
            size = Mathf.Clamp(size, 8, 256);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0
            };
            var px = new Color[size * size];
            float half = size * 0.5f;
            float inv = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) * inv;
                    float dy = (y - half + 0.5f) * inv;
                    float r2 = dx * dx + dy * dy;
                    // Soft core + Gaussian falloff — edge Alpha ~0 so billboards never show hard square plates.
                    float a = Mathf.Exp(-r2 * falloff);
                    a *= Mathf.Clamp01(1.15f - Mathf.Sqrt(r2));
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        public static Texture2D BuildSoftRectAlpha(int size, float edgeSoft = 0.18f)
        {
            size = Mathf.Clamp(size, 8, 256);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0
            };
            float soft = Mathf.Clamp(edgeSoft, 0.05f, 0.45f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float v = y / (float)(size - 1);
                float ax = Mathf.Clamp01(Mathf.Min(u, 1f - u) / soft);
                float ay = Mathf.Clamp01(Mathf.Min(v, 1f - v) / soft);
                float a = Mathf.SmoothStep(0f, 1f, ax) * Mathf.SmoothStep(0f, 1f, ay);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
