using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen web v2.49.16 src/rendering/floor-reflect.js:
    /// Mirrors the main camera across the y = 0 court plane into a half-res RenderTexture
    /// and composites warm maple Fresnel-modulated planar reflections onto the court floor.
    /// Works in both Play Mode (per-frame) and Edit Mode (explicit RenderReflectionForCamera).
    /// </summary>
    public sealed class PlanarFloorReflection : MonoBehaviour
    {
        private Camera reflectionCam;
        private RenderTexture reflectionRT;
        private GameObject overlayQuad;
        private Material overlayMat;
        private bool isActive;
        private float reflectionStrength = 0.42f;

        public void SetEnabled(bool enabled, float strength = 0.44f)
        {
            isActive = enabled;
            reflectionStrength = strength;
            EnsureResources();
            if (overlayQuad != null) overlayQuad.SetActive(enabled);
            if (overlayMat != null && overlayMat.HasProperty("_Strength"))
                overlayMat.SetFloat("_Strength", reflectionStrength);
        }

        private void EnsureResources()
        {
            if (reflectionRT == null)
            {
                reflectionRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
                {
                    name = "CourtPlanarReflectionRT",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                reflectionRT.Create();
            }

            if (reflectionCam == null)
            {
                var camGo = new GameObject("PlanarFloorReflectionCamera");
                camGo.transform.SetParent(transform, false);
                camGo.hideFlags = HideFlags.HideAndDontSave;
                reflectionCam = camGo.AddComponent<Camera>();
                reflectionCam.enabled = false;
                reflectionCam.targetTexture = reflectionRT;
                reflectionCam.clearFlags = CameraClearFlags.SolidColor;
                reflectionCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                reflectionCam.allowHDR = false;
                reflectionCam.allowMSAA = false;
            }

            if (overlayQuad == null)
            {
                Shader shader = Resources.Load<Shader>("AiBA/Shaders/CourtPlanarReflectionOverlay")
                    ?? Shader.Find("AiBA/CourtPlanarReflectionOverlay");
                if (shader == null) return;

                overlayMat = new Material(shader);
                overlayMat.SetTexture("_ReflectionTex", reflectionRT);
                overlayMat.SetFloat("_Strength", reflectionStrength);

                overlayQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                overlayQuad.name = "CourtPlanarReflectionOverlay";
                overlayQuad.transform.SetParent(transform, false);
                overlayQuad.transform.position = new Vector3(0f, 0.003f, TrainingGymConfig.CourtCenterZ);
                overlayQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                overlayQuad.transform.localScale = new Vector3(TrainingGymConfig.CourtWidth, TrainingGymConfig.CourtLength, 1f);
                var col = overlayQuad.GetComponent<Collider>();
                if (col != null) DestroySafe(col);
                var mr = overlayQuad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = overlayMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void LateUpdate()
        {
            if (!isActive || !Application.isPlaying) return;
            Camera main = Camera.main;
            if (main != null) RenderReflectionForCamera(main);
        }

        /// <summary>
        /// Renders one planar reflection pass mirrored across y = 0 for the supplied camera.
        /// Can be invoked explicitly in Edit Mode right before taking verification screenshots.
        /// </summary>
        public void RenderReflectionForCamera(Camera sourceCam)
        {
            if (!isActive || sourceCam == null) return;
            EnsureResources();
            if (reflectionCam == null || reflectionRT == null || overlayQuad == null) return;

            bool prevOverlay = overlayQuad.activeSelf;
            overlayQuad.SetActive(false);

            Vector3 p = sourceCam.transform.position;
            Vector3 fwd = sourceCam.transform.forward;
            Vector3 reflPos = new Vector3(p.x, -p.y, p.z);
            Vector3 reflFwd = new Vector3(fwd.x, -fwd.y, fwd.z);
            if (reflFwd.sqrMagnitude < 1e-5f) reflFwd = Vector3.forward;

            reflectionCam.transform.position = reflPos;
            reflectionCam.transform.rotation = Quaternion.LookRotation(reflFwd.normalized, Vector3.up);
            reflectionCam.fieldOfView = sourceCam.fieldOfView;
            reflectionCam.aspect = sourceCam.aspect;
            reflectionCam.nearClipPlane = sourceCam.nearClipPlane;
            reflectionCam.farClipPlane = sourceCam.farClipPlane;
            reflectionCam.cullingMask = sourceCam.cullingMask;
            reflectionCam.clearFlags = CameraClearFlags.SolidColor;
            reflectionCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            reflectionCam.targetTexture = reflectionRT;

            reflectionCam.Render();

            overlayQuad.SetActive(prevOverlay);
        }

        private void OnDestroy()
        {
            if (reflectionCam != null)
            {
                reflectionCam.targetTexture = null;
                DestroySafe(reflectionCam.gameObject);
            }
            if (reflectionRT != null)
            {
                reflectionRT.Release();
                DestroySafe(reflectionRT);
            }
            if (overlayMat != null) DestroySafe(overlayMat);
            if (overlayQuad != null) DestroySafe(overlayQuad);
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
