using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen Web src/rendering/floor-reflect.js:
    /// Mirrors the active camera across the court plane (y = courtY) into a half-resolution
    /// RGBA RenderTexture (transparent background = reflection mask) so players, balls,
    /// stanchions &amp; courtside boards reflect softly in the varnished maple floor.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class AiBAPlanarFloorReflection : MonoBehaviour
    {
        public float courtY = 0.015f;
        [Range(0f, 0.8f)] public float reflectionStrength = 0.45f; // floor-reflect.js:162 theater90s = min(0.45, 0.62*1.45)
        public bool activeForCurrentVenue = true;

        private Camera mainCam;
        private Camera reflCam;
        private RenderTexture reflRT;
        private readonly List<Renderer> hiddenFloorRenderers = new List<Renderer>();

        private static readonly int TexId = Shader.PropertyToID("_AiBAFloorReflTex");
        private static readonly int StrengthId = Shader.PropertyToID("_AiBAFloorReflStrength");
        private static readonly int TexelId = Shader.PropertyToID("_AiBAFloorReflTexel");

        private void OnDisable()
        {
            Shader.SetGlobalFloat(StrengthId, 0f);
            Cleanup();
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        private void Cleanup()
        {
            if (reflRT != null)
            {
                reflRT.Release();
                if (Application.isPlaying) Destroy(reflRT);
                else DestroyImmediate(reflRT);
                reflRT = null;
            }
            if (reflCam != null)
            {
                if (Application.isPlaying) Destroy(reflCam.gameObject);
                else DestroyImmediate(reflCam.gameObject);
                reflCam = null;
            }
        }

        private void OnPreCull()
        {
            RenderReflectionNow(GetComponent<Camera>());
        }

        /// <summary>
        /// Explicit render entry point (used both by OnPreCull in live gameplay and batchmode capture).
        /// </summary>
        public void RenderReflectionNow(Camera sourceCam, int targetWidth = 0, int targetHeight = 0)
        {
            if (!activeForCurrentVenue || sourceCam == null || reflectionStrength <= 0.001f)
            {
                Shader.SetGlobalFloat(StrengthId, 0f);
                return;
            }
            mainCam = sourceCam;

            int w = targetWidth > 0 ? Mathf.Max(2, targetWidth / 2) : Mathf.Max(2, sourceCam.pixelWidth / 2);
            int h = targetHeight > 0 ? Mathf.Max(2, targetHeight / 2) : Mathf.Max(2, sourceCam.pixelHeight / 2);
            if (reflRT == null || reflRT.width != w || reflRT.height != h)
            {
                if (reflRT != null)
                {
                    reflRT.Release();
                    if (Application.isPlaying) Destroy(reflRT);
                    else DestroyImmediate(reflRT);
                }
                reflRT = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32)
                {
                    name = "AiBA_PlanarFloorReflectionRT",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                reflRT.Create();
            }

            if (reflCam == null)
            {
                var go = new GameObject("AiBA_PlanarReflectionCamera") { hideFlags = HideFlags.HideAndDontSave };
                reflCam = go.AddComponent<Camera>();
                reflCam.enabled = false;
            }

            reflCam.CopyFrom(sourceCam);
            reflCam.clearFlags = CameraClearFlags.SolidColor;
            reflCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // Transparent alpha = reflection mask (floor-reflect.js:8)
            reflCam.targetTexture = reflRT;
            reflCam.allowHDR = false;

            // Compute planar reflection matrix across y = courtY
            Vector4 plane = new Vector4(0f, 1f, 0f, -courtY);
            Matrix4x4 reflMat = CalculateReflectionMatrix(plane);
            reflCam.worldToCameraMatrix = sourceCam.worldToCameraMatrix * reflMat;

            // Oblique near-clip plane at y = courtY so nothing below the floor leaks into the reflection
            Vector4 clipPlane = CameraSpacePlane(reflCam, new Vector3(0f, courtY, 0f), Vector3.up, 1f);
            reflCam.projectionMatrix = sourceCam.CalculateObliqueMatrix(clipPlane);

            // Temporarily hide courtFloor/courtZone/courtLine renderers so the floor doesn't reflect itself
            hiddenFloorRenderers.Clear();
            var allRenderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null || !r.enabled) continue;
                string n = r.gameObject.name;
                if (n.IndexOf("courtFloor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("courtZone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("courtLine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("courtMark", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("MapleCourtFloor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("GymApronFloor", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.enabled = false;
                    hiddenFloorRenderers.Add(r);
                }
            }

            bool prevInvert = GL.invertCulling;
            GL.invertCulling = true;
            try
            {
                reflCam.Render();
            }
            finally
            {
                GL.invertCulling = prevInvert;
                for (int i = 0; i < hiddenFloorRenderers.Count; i++)
                    if (hiddenFloorRenderers[i] != null) hiddenFloorRenderers[i].enabled = true;
                hiddenFloorRenderers.Clear();
            }

            Shader.SetGlobalTexture(TexId, reflRT);
            Shader.SetGlobalFloat(StrengthId, reflectionStrength);
            Shader.SetGlobalVector(TexelId, new Vector4(1f / w, 1f / h, 0f, 0f));
        }

        private static Matrix4x4 CalculateReflectionMatrix(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x;
            m.m01 = -2f * p.x * p.y;
            m.m02 = -2f * p.x * p.z;
            m.m03 = -2f * p.w * p.x;

            m.m10 = -2f * p.y * p.x;
            m.m11 = 1f - 2f * p.y * p.y;
            m.m12 = -2f * p.y * p.z;
            m.m13 = -2f * p.w * p.y;

            m.m20 = -2f * p.z * p.x;
            m.m21 = -2f * p.z * p.y;
            m.m22 = 1f - 2f * p.z * p.z;
            m.m23 = -2f * p.w * p.z;
            return m;
        }

        private static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * 0.02f;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cpos = m.MultiplyPoint(offsetPos);
            Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }
    }
}
