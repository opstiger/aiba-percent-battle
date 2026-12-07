using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen Web src/rendering/grade.js:
    /// Multi-pass Selective Highlight Bloom, Depth Micro-SSAO, Far-Field Optical DoF,
    /// Three.js ACESFilmic Tone Mapping, Toe-protected Contrast + Lift, Venue LUT,
    /// Highlight Shoulder, 35mm Micro-Grain &amp; Aspect-Corrected Vignette.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class AiBAFilmicGrade : MonoBehaviour
    {
        [Range(0.4f, 2.0f)] public float exposure = 0.90f;
        [Range(0.7f, 1.4f)] public float contrast = 1.04f;
        [Range(0.5f, 1.3f)] public float saturation = 0.94f;
        [Range(-0.05f, 0.08f)] public float lift = 0.0f;
        [Range(0.0f, 1.0f)] public float shadowKeep = 0.32f;
        [Range(0.05f, 0.6f)] public float toeEnd = 0.26f;
        public Vector3 warmTint = Vector3.one;

        [Range(0.4f, 1.2f)] public float bloomThreshold = 0.84f;
        [Range(0.0f, 0.8f)] public float bloomStrength = 0.0f;
        public bool highlightsOnly = true;

        [Range(0.0f, 0.6f)] public float vignette = 0.08f;
        [Range(0.0f, 0.8f)] public float vigInner = 0.28f;
        [Range(0.6f, 1.6f)] public float vigOuter = 1.16f;

        [Range(0.0f, 0.8f)] public float dofStrength = 0.0f;
        public float dofNear = 11.0f;
        public float dofFar = 32.0f;

        [Range(0.0f, 0.8f)] public float aoStrength = 0.0f;
        public bool arenaGradeLut = false;
        public bool meadowGradeLut = false;
        public bool forestGradeLut = false;
        public bool castleGradeLut = false;
        public bool lunarGradeLut = false;
        [Range(0.0f, 1.0f)] public float meadowGold = 0.08f;
        [Range(0.0f, 0.03f)] public float grainAmp = 0.010f;

        private Material gradeMat;

        /// <summary>
        /// Applies the exact frozen Web grade.js LOOKS + modernLook parameters for a venue.
        /// </summary>
        public void ApplyVenuePreset(string venueId)
        {
            // U-COLOR-01 unique writer for grade fields.
            // Numbers = frozen Web grade.js LOOKS (+ modernLook contrast/sat multiply) and
            // exposure = LOOKS.exposure * core.js toneMappingExposure(0.94).
            // Do not invent a prettier grade (golden R8). Downstream applicators may only re-assert.
            const float ToneMapExposure = 0.94f;
            ResetLutFlags();
            switch (venueId)
            {
                case "theater90s":
                    // LOOKS theater90s + modernLook.theater90s
                    exposure = 0.90f * ToneMapExposure;           // 0.846
                    contrast = 1.04f * 1.035f;                   // 1.0764
                    saturation = 0.88f * 1.07f;                  // 0.9416
                    lift = 0.018f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.020f, 1.003f, 0.974f);
                    bloomThreshold = 0.84f;
                    bloomStrength = 0.26f;
                    highlightsOnly = true;
                    vignette = 0.30f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.36f;
                    dofNear = 11.0f;
                    dofFar = 32.0f;
                    aoStrength = 0.40f;
                    arenaGradeLut = true;
                    grainAmp = 0.010f;
                    break;

                case "indoor":
                    // LOOKS indoor + modernLook.indoor
                    exposure = 1.00f * ToneMapExposure;           // 0.940
                    contrast = 1.18f * 1.018f;                   // 1.20124
                    saturation = 1.055f * 1.08f;                 // 1.1394
                    lift = -0.009f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.012f, 1.000f, 0.980f);
                    bloomThreshold = 0.87f;
                    bloomStrength = 0.36f;
                    highlightsOnly = true;
                    vignette = 0.23f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.39f;
                    dofNear = 12.0f;
                    dofFar = 39.0f;
                    aoStrength = 0.48f;
                    arenaGradeLut = true;
                    grainAmp = 0.010f;
                    break;

                case "flowerCourt":
                    // LOOKS flowerCourt + modernLook.flowerCourt
                    exposure = 1.00f * ToneMapExposure;           // 0.940
                    contrast = 1.075f * 1.024f;                  // 1.1008
                    saturation = 1.035f * 1.105f;                // 1.143675
                    lift = -0.004f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.005f, 1.000f, 0.990f);
                    bloomThreshold = 0.88f;
                    bloomStrength = 0.29f;
                    highlightsOnly = true;
                    vignette = 0.12f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.39f;
                    dofNear = 19.0f;
                    dofFar = 59.0f;
                    aoStrength = 0.34f;
                    meadowGradeLut = true;
                    meadowGold = 0.08f;
                    grainAmp = 0.012f;
                    break;

                case "rainforest":
                    // LOOKS rainforest (no modernLook)
                    exposure = 1.015f * ToneMapExposure;          // 0.9541
                    contrast = 1.065f;
                    saturation = 1.025f;
                    lift = 0.0f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.018f, 1.002f, 0.980f);
                    bloomThreshold = 0.84f;
                    bloomStrength = 0.33f;
                    highlightsOnly = true;
                    vignette = 0.13f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.42f;
                    dofNear = 15.0f;
                    dofFar = 49.0f;
                    aoStrength = 0.30f;
                    forestGradeLut = true;
                    grainAmp = 0.012f;
                    break;

                case "walkingCastle":
                    // LOOKS walkingCastle + modernLook.walkingCastle
                    exposure = 0.995f * ToneMapExposure;          // 0.9353
                    contrast = 1.09f * 1.02f;                    // 1.1118
                    saturation = 0.94f * 1.06f;                  // 0.9964
                    lift = 0.004f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.008f, 1.002f, 0.994f);
                    bloomThreshold = 0.88f;
                    bloomStrength = 0.18f;
                    highlightsOnly = true;
                    vignette = 0.12f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.34f;
                    dofNear = 24.0f;
                    dofFar = 115.0f;
                    aoStrength = 0.42f;
                    castleGradeLut = true;
                    grainAmp = 0.012f;
                    break;

                case "lunarCrater":
                    // LOOKS lunarCrater (no modernLook)
                    exposure = 1.00f * ToneMapExposure;           // 0.940
                    contrast = 1.12f;
                    saturation = 1.015f;
                    lift = -0.004f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.005f, 1.000f, 1.008f);
                    bloomThreshold = 0.90f;
                    bloomStrength = 0.31f;
                    highlightsOnly = true;
                    vignette = 0.15f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.42f;
                    dofNear = 16.0f;
                    dofFar = 52.0f;
                    aoStrength = 0.32f;
                    lunarGradeLut = true;
                    grainAmp = 0.012f;
                    break;

                case "christmasEve":
                    // Web has no christmasEve LOOKS key → outdoor LOOKS
                    exposure = 1.00f * ToneMapExposure;           // 0.940
                    contrast = 1.06f;
                    saturation = 1.03f;
                    lift = -0.002f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = new Vector3(1.000f, 1.000f, 1.000f);
                    bloomThreshold = 0.84f;
                    bloomStrength = 0.26f;
                    highlightsOnly = false;
                    vignette = 0.16f;
                    vigInner = 0.28f;
                    vigOuter = 1.16f;
                    dofStrength = 0.39f;
                    dofNear = 19.0f;
                    dofFar = 59.0f;
                    aoStrength = 0.28f;
                    grainAmp = 0.010f;
                    break;

                default:
                    exposure = 1.00f * ToneMapExposure;
                    contrast = 1.06f;
                    saturation = 1.03f;
                    lift = -0.002f;
                    shadowKeep = 0.32f;
                    toeEnd = 0.26f;
                    warmTint = Vector3.one;
                    bloomThreshold = 0.84f;
                    bloomStrength = 0.0f;
                    highlightsOnly = false;
                    vignette = 0.16f;
                    dofStrength = 0.0f;
                    aoStrength = 0.0f;
                    grainAmp = 0.010f;
                    break;
            }
        }

        private void ResetLutFlags()
        {
            arenaGradeLut = false;
            meadowGradeLut = false;
            forestGradeLut = false;
            castleGradeLut = false;
            lunarGradeLut = false;
        }

        private void OnEnable()
        {
            var cam = GetComponent<Camera>();
            if (cam != null) cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        private void OnDisable()
        {
            if (gradeMat != null)
            {
                if (Application.isPlaying) Destroy(gradeMat);
                else DestroyImmediate(gradeMat);
                gradeMat = null;
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            var cam = GetComponent<Camera>();
            if (cam != null && (cam.depthTextureMode & DepthTextureMode.Depth) == 0)
                cam.depthTextureMode |= DepthTextureMode.Depth;

            if (gradeMat == null)
            {
                Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAFilmicGrade") ?? Shader.Find("Hidden/AiBA/FilmicGrade");
                if (sh != null) gradeMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (gradeMat == null)
            {
                Graphics.Blit(src, dest);
                return;
            }

            // Half-res separable blur buffer for Selective Bloom, Light-Wrap & Far-Field DoF
            int bw = Mathf.Max(2, src.width / 2);
            int bh = Mathf.Max(2, src.height / 2);
            var rtA = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.ARGBHalf);
            var rtB = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.ARGBHalf);
            rtA.filterMode = FilterMode.Bilinear;
            rtB.filterMode = FilterMode.Bilinear;

            gradeMat.SetFloat("_BloomThreshold", bloomThreshold);
            Graphics.Blit(src, rtA, gradeMat, 0); // Downsample + bright mask
            Graphics.Blit(rtA, rtB, gradeMat, 1); // Blur H
            Graphics.Blit(rtB, rtA, gradeMat, 2); // Blur V

            gradeMat.SetTexture("_BlurTex", rtA);
            gradeMat.SetFloat("_Exposure", exposure);
            gradeMat.SetFloat("_Contrast", contrast);
            gradeMat.SetFloat("_Saturation", saturation);
            gradeMat.SetFloat("_Lift", lift);
            gradeMat.SetFloat("_ShadowKeep", shadowKeep);
            gradeMat.SetFloat("_ToeEnd", toeEnd);
            gradeMat.SetVector("_Warm", new Vector4(warmTint.x, warmTint.y, warmTint.z, 0f));
            gradeMat.SetFloat("_BloomStrength", bloomStrength);
            gradeMat.SetFloat("_HighlightsOnly", highlightsOnly ? 1f : 0f);
            gradeMat.SetFloat("_Vignette", vignette);
            gradeMat.SetFloat("_VigInner", vigInner);
            gradeMat.SetFloat("_VigOuter", vigOuter);
            gradeMat.SetFloat("_DofStrength", dofStrength);
            gradeMat.SetFloat("_DofNear", dofNear);
            gradeMat.SetFloat("_DofFar", dofFar);
            gradeMat.SetFloat("_AoStrength", aoStrength);
            gradeMat.SetFloat("_ArenaGrade", arenaGradeLut ? 1f : 0f);
            gradeMat.SetFloat("_MeadowGrade", meadowGradeLut ? 1f : 0f);
            gradeMat.SetFloat("_MeadowGold", meadowGold);
            gradeMat.SetFloat("_ForestGrade", forestGradeLut ? 1f : 0f);
            gradeMat.SetFloat("_CastleGrade", castleGradeLut ? 1f : 0f);
            gradeMat.SetFloat("_LunarGrade", lunarGradeLut ? 1f : 0f);
            if (cam != null)
            {
                gradeMat.SetMatrix("_CamInvProj", cam.projectionMatrix.inverse);
                gradeMat.SetMatrix("_CamToWorld", cam.cameraToWorldMatrix);
            }
            gradeMat.SetFloat("_GrainAmp", grainAmp);
            gradeMat.SetFloat("_UseDepth", 1f);

            Graphics.Blit(src, dest, gradeMat, 3);

            RenderTexture.ReleaseTemporary(rtA);
            RenderTexture.ReleaseTemporary(rtB);
        }
    }
}
