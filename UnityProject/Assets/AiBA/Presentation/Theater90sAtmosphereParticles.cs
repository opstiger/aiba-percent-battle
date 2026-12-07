using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen Web src/rendering/environments.js lines 744-794 &amp; 834-863:
    /// - 44 soft camera-facing billboard smoke puffs (theaterPuffs)
    /// - 130 warm-white spotlight dust motes (theaterMotes)
    /// Mounted at world origin alongside theater90s_APlus.prefab in both live gameplay &amp; verification.
    /// </summary>
    [ExecuteAlways]
    public sealed class Theater90sAtmosphereParticles : MonoBehaviour
    {
        private Mesh puffMesh;
        private Mesh moteMesh;
        private Material puffMat;
        private Material moteMat;

        private void OnEnable()
        {
            BuildIfNeeded();
        }

        private void OnDisable()
        {
            Cleanup();
        }

        public void BuildIfNeeded()
        {
            if (transform.Find("Theater90s_SmokePuffs_44") != null) return;

            Shader sh = Resources.Load<Shader>("AiBA/Shaders/TheaterSmokePuff") ?? Shader.Find("AiBA/TheaterSmokePuff");
            if (sh == null) return;

            // 1) 44 soft smoke puffs (exact environments.js:748-763, X mirrored for Unity LH)
            const int puffCount = 44;
            var pVerts = new Vector3[puffCount * 4];
            var pUv0 = new Vector2[puffCount * 4];
            var pUv1 = new Vector2[puffCount * 4];
            var pTris = new int[puffCount * 6];
            for (int i = 0; i < puffCount; i++)
            {
                float a = (i / (float)puffCount) * Mathf.PI * 2f + ((i * 17) % 11) * 0.19f;
                float rad = 3.2f + ((i * 37) % 100) / 100f * 12.5f;
                float px = -Mathf.Cos(a) * rad; // X mirrored
                float py = 3.6f + ((i * 53) % 100) / 100f * 7.2f;
                float pz = -3.5f + Mathf.Sin(a) * rad * 0.82f;
                float sz = (0.75f + ((i * 41) % 100) / 100f * 0.75f) * 3.8f;
                WriteBillboardQuad(i, new Vector3(px, py, pz), sz, a, pVerts, pUv0, pUv1, pTris);
            }
            puffMesh = new Mesh { name = "Theater90s_SmokePuffs_44" };
            puffMesh.vertices = pVerts;
            puffMesh.uv = pUv0;
            puffMesh.uv2 = pUv1;
            puffMesh.triangles = pTris;
            puffMesh.bounds = new Bounds(new Vector3(0f, 7f, -3.5f), new Vector3(40f, 16f, 40f));

            puffMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            puffMat.SetColor("_Color", new Color(0.36f, 0.46f, 0.60f, 1f));
            puffMat.SetFloat("_Alpha", 0.068f);
            puffMat.SetFloat("_IsMote", 0f);

            var pGo = new GameObject("Theater90s_SmokePuffs_44");
            pGo.transform.SetParent(transform, false);
            pGo.AddComponent<MeshFilter>().sharedMesh = puffMesh;
            var pr = pGo.AddComponent<MeshRenderer>();
            pr.sharedMaterial = puffMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            // 2) 130 glowing spotlight dust motes (exact environments.js:842-857, X mirrored for Unity LH)
            const int moteCount = 130;
            var mVerts = new Vector3[moteCount * 4];
            var mUv0 = new Vector2[moteCount * 4];
            var mUv1 = new Vector2[moteCount * 4];
            var mTris = new int[moteCount * 6];
            for (int i = 0; i < moteCount; i++)
            {
                float s1 = ((i * 73 + 19) % 100) / 100f;
                float s2 = ((i * 41 + 7) % 100) / 100f;
                float s3 = ((i * 29 + 53) % 100) / 100f;
                float mx = -(s1 - 0.5f) * 22f; // X mirrored
                float my = 1.2f + s2 * 9.2f;
                float mz = -11.5f + s3 * 19.0f;
                WriteBillboardQuad(i, new Vector3(mx, my, mz), 0.14f, s1 * 6.283f, mVerts, mUv0, mUv1, mTris);
            }
            moteMesh = new Mesh { name = "Theater90s_DustMotes_130" };
            moteMesh.vertices = mVerts;
            moteMesh.uv = mUv0;
            moteMesh.uv2 = mUv1;
            moteMesh.triangles = mTris;
            moteMesh.bounds = new Bounds(new Vector3(0f, 5.8f, -2f), new Vector3(26f, 12f, 24f));

            moteMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            moteMat.SetColor("_Color", new Color(1.0f, 0.95f, 0.87f, 1f));
            moteMat.SetFloat("_Alpha", 0.34f);
            moteMat.SetFloat("_IsMote", 1f);

            var mGo = new GameObject("Theater90s_DustMotes_130");
            mGo.transform.SetParent(transform, false);
            mGo.AddComponent<MeshFilter>().sharedMesh = moteMesh;
            var mr = mGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = moteMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void WriteBillboardQuad(int i, Vector3 center, float size, float phase,
            Vector3[] verts, Vector2[] uv0, Vector2[] uv1, int[] tris)
        {
            int vi = i * 4;
            verts[vi + 0] = center;
            verts[vi + 1] = center;
            verts[vi + 2] = center;
            verts[vi + 3] = center;
            uv0[vi + 0] = new Vector2(0f, 0f);
            uv0[vi + 1] = new Vector2(1f, 0f);
            uv0[vi + 2] = new Vector2(1f, 1f);
            uv0[vi + 3] = new Vector2(0f, 1f);
            uv1[vi + 0] = new Vector2(size, phase);
            uv1[vi + 1] = new Vector2(size, phase);
            uv1[vi + 2] = new Vector2(size, phase);
            uv1[vi + 3] = new Vector2(size, phase);

            int ti = i * 6;
            tris[ti + 0] = vi + 0;
            tris[ti + 1] = vi + 2;
            tris[ti + 2] = vi + 1;
            tris[ti + 3] = vi + 0;
            tris[ti + 4] = vi + 3;
            tris[ti + 5] = vi + 2;
        }

        private void Cleanup()
        {
            if (puffMesh != null) { if (Application.isPlaying) Destroy(puffMesh); else DestroyImmediate(puffMesh); puffMesh = null; }
            if (moteMesh != null) { if (Application.isPlaying) Destroy(moteMesh); else DestroyImmediate(moteMesh); moteMesh = null; }
            if (puffMat != null) { if (Application.isPlaying) Destroy(puffMat); else DestroyImmediate(puffMat); puffMat = null; }
            if (moteMat != null) { if (Application.isPlaying) Destroy(moteMat); else DestroyImmediate(moteMat); moteMat = null; }
        }
    }
}
