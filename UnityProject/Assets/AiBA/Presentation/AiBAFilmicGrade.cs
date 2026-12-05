using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Cross-venue Three.js r187 ACESFilmicToneMapping &amp; broadcast color grade post-process (port of src/rendering/grade.js).
    /// Ensures highlights (Apollo gold foil, solar corona, arena spotlights) roll off softly instead of clipping.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class AiBAFilmicGrade : MonoBehaviour
    {
        [Range(0.5f, 2.0f)] public float exposure = 1.08f;
        [Range(0.5f, 1.3f)] public float saturation = 0.92f;
        [Range(0.0f, 0.4f)] public float vignette = 0.08f;

        private Material gradeMat;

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
            gradeMat.SetFloat("_Exposure", exposure);
            gradeMat.SetFloat("_Saturation", saturation);
            gradeMat.SetFloat("_Vignette", vignette);
            Graphics.Blit(src, dest, gradeMat);
        }
    }
}
