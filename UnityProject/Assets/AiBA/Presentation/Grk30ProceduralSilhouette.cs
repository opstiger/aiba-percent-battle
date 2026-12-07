using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-30 · Exclusive static mesh helpers for layered / tapered silhouettes.
    /// Not a second venue controller (PIT-04): call sites stay inside Grok-owned builders.
    /// These remain procedural proxies — not Web GLBs — but kill obvious stacked-cylinder /
    /// solid-cube hero placeholders that F5 flagged.
    /// </summary>
    public static class Grk30ProceduralSilhouette
    {
        public const string Mark = "GRK30";

        public static Mesh RoundedBox(float sx, float sy, float sz, float bevel, int bevelSeg = 2, List<Mesh> sink = null)
        {
            bevel = Mathf.Clamp(bevel, 0.01f, Mathf.Min(sx, sy, sz) * 0.45f);
            bevelSeg = Mathf.Clamp(bevelSeg, 1, 4);
            // Approximate rounded box via subdivided cube + vertex push toward beveled AABB.
            // Cheap silhouette upgrade vs PrimitiveType.Cube with hard corners.
            int n = 2 + bevelSeg;
            var verts = new List<Vector3>(n * n * n);
            var norms = new List<Vector3>(n * n * n);
            var uvs = new List<Vector2>(n * n * n);
            var tris = new List<int>(n * n * n * 6);

            float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;
            float ix = hx - bevel, iy = hy - bevel, iz = hz - bevel;

            int Index(int x, int y, int z) => (y * n + z) * n + x;

            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float tx = x / (float)(n - 1);
                float ty = y / (float)(n - 1);
                float tz = z / (float)(n - 1);
                Vector3 p = new Vector3(
                    Mathf.Lerp(-hx, hx, tx),
                    Mathf.Lerp(-hy, hy, ty),
                    Mathf.Lerp(-hz, hz, tz));

                // Soften corners: clamp interior then expand by bevel along outward normal of the shrunk box.
                Vector3 q = new Vector3(
                    Mathf.Clamp(p.x, -ix, ix),
                    Mathf.Clamp(p.y, -iy, iy),
                    Mathf.Clamp(p.z, -iz, iz));
                Vector3 d = p - q;
                if (d.sqrMagnitude > 1e-8f)
                    p = q + d.normalized * bevel;
                else
                    p = q;

                verts.Add(p);
                norms.Add(p.normalized);
                uvs.Add(new Vector2(tx, ty));
            }

            void Quad(int a, int b, int c, int d)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }

            // Faces — only outer shell cells
            for (int y = 0; y < n - 1; y++)
            for (int z = 0; z < n - 1; z++)
            {
                Quad(Index(0, y, z), Index(0, y + 1, z), Index(0, y + 1, z + 1), Index(0, y, z + 1));
                Quad(Index(n - 1, y, z), Index(n - 1, y, z + 1), Index(n - 1, y + 1, z + 1), Index(n - 1, y + 1, z));
            }
            for (int x = 0; x < n - 1; x++)
            for (int z = 0; z < n - 1; z++)
            {
                Quad(Index(x, 0, z), Index(x, 0, z + 1), Index(x + 1, 0, z + 1), Index(x + 1, 0, z));
                Quad(Index(x, n - 1, z), Index(x + 1, n - 1, z), Index(x + 1, n - 1, z + 1), Index(x, n - 1, z + 1));
            }
            for (int x = 0; x < n - 1; x++)
            for (int y = 0; y < n - 1; y++)
            {
                Quad(Index(x, y, 0), Index(x + 1, y, 0), Index(x + 1, y + 1, 0), Index(x, y + 1, 0));
                Quad(Index(x, y, n - 1), Index(x, y + 1, n - 1), Index(x + 1, y + 1, n - 1), Index(x + 1, y, n - 1));
            }

            var mesh = Finish("GRK30_RoundedBox", verts, norms, uvs, tris, sink);
            return mesh;
        }

        public static Mesh PitchedRoof(float width, float height, float depth, float overhang = 0.12f, List<Mesh> sink = null)
        {
            float hx = width * 0.5f + overhang;
            float hz = depth * 0.5f + overhang;
            float ridge = height;
            var verts = new List<Vector3>
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx, 0f,  hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3(0f, ridge, -hz),
                new Vector3(0f, ridge,  hz),
            };
            var tris = new List<int>
            {
                // left slope
                0, 4, 5, 0, 5, 3,
                // right slope
                1, 2, 5, 1, 5, 4,
                // front gable
                0, 1, 4,
                // back gable
                3, 5, 2,
                // underside
                0, 3, 2, 0, 2, 1
            };
            var norms = new List<Vector3>(verts.Count);
            var uvs = new List<Vector2>(verts.Count);
            for (int i = 0; i < verts.Count; i++)
            {
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(verts[i].x / width + 0.5f, verts[i].z / depth + 0.5f));
            }
            return Finish("GRK30_PitchedRoof", verts, norms, uvs, tris, sink, recalcNormals: true);
        }

        public static Mesh TaperedChimney(float bottomR, float topR, float height, int segments = 10, List<Mesh> sink = null)
        {
            segments = Mathf.Clamp(segments, 6, 24);
            var verts = new List<Vector3>((segments + 1) * 2 + 2);
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * bottomR, 0f, s * bottomR));
                norms.Add(new Vector3(c, 0f, s));
                uvs.Add(new Vector2(t, 0f));
                verts.Add(new Vector3(c * topR, height, s * topR));
                norms.Add(new Vector3(c, 0f, s));
                uvs.Add(new Vector2(t, 1f));
            }
            int bottomCenter = verts.Count;
            verts.Add(new Vector3(0f, 0f, 0f));
            norms.Add(Vector3.down);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i < segments; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = (i + 1) * 2;
                int t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(t1);
                tris.Add(b0); tris.Add(t1); tris.Add(b1);
                tris.Add(bottomCenter); tris.Add(b1); tris.Add(b0);
                tris.Add(topCenter); tris.Add(t0); tris.Add(t1);
            }
            return Finish("GRK30_TaperedChimney", verts, norms, uvs, tris, sink);
        }

        public static Mesh TaperedEar(float length, float baseW, float tipW, float thickness, int segs = 6, List<Mesh> sink = null)
        {
            segs = Mathf.Clamp(segs, 3, 12);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Two-sided tapered blade (front/back) — kills capsule-ear silhouette.
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float y = t * length;
                float w = Mathf.Lerp(baseW, tipW, t) * 0.5f;
                float th = Mathf.Lerp(thickness, thickness * 0.35f, t) * 0.5f;
                // front L/R, back L/R
                verts.Add(new Vector3(-w, y, th));
                verts.Add(new Vector3( w, y, th));
                verts.Add(new Vector3(-w, y, -th));
                verts.Add(new Vector3( w, y, -th));
                for (int k = 0; k < 4; k++)
                {
                    norms.Add(Vector3.forward); // recalc later
                    uvs.Add(new Vector2(k % 2, t));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                int b = i * 4;
                int n = b + 4;
                // front
                tris.Add(b); tris.Add(n); tris.Add(n + 1);
                tris.Add(b); tris.Add(n + 1); tris.Add(b + 1);
                // back
                tris.Add(b + 2); tris.Add(b + 3); tris.Add(n + 3);
                tris.Add(b + 2); tris.Add(n + 3); tris.Add(n + 2);
                // left
                tris.Add(b); tris.Add(b + 2); tris.Add(n + 2);
                tris.Add(b); tris.Add(n + 2); tris.Add(n);
                // right
                tris.Add(b + 1); tris.Add(n + 1); tris.Add(n + 3);
                tris.Add(b + 1); tris.Add(n + 3); tris.Add(b + 3);
            }
            return Finish("GRK30_TaperedEar", verts, norms, uvs, tris, sink, recalcNormals: true);
        }

        public static Mesh OvalBody(float rx, float ry, float rz, int lon = 12, int lat = 8, List<Mesh> sink = null)
        {
            lon = Mathf.Clamp(lon, 8, 24);
            lat = Mathf.Clamp(lat, 6, 16);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float v = y / (float)lat;
                float phi = v * Mathf.PI;
                float sy = Mathf.Cos(phi);
                float sr = Mathf.Sin(phi);
                for (int x = 0; x <= lon; x++)
                {
                    float u = x / (float)lon;
                    float th = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(th) * sr, sy, Mathf.Sin(th) * sr);
                    Vector3 p = new Vector3(n.x * rx, n.y * ry, n.z * rz);
                    verts.Add(p);
                    norms.Add(n.normalized);
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i0 = y * (lon + 1) + x;
                int i1 = i0 + lon + 1;
                tris.Add(i0); tris.Add(i1); tris.Add(i0 + 1);
                tris.Add(i0 + 1); tris.Add(i1); tris.Add(i1 + 1);
            }
            return Finish("GRK30_OvalBody", verts, norms, uvs, tris, sink);
        }

        public static Mesh Octahedron(float radius, List<Mesh> sink = null)
        {
            var verts = new List<Vector3>
            {
                new Vector3(0f, radius, 0f),
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, -radius),
                new Vector3(0f, -radius, 0f),
            };
            var tris = new List<int>
            {
                0,1,2, 0,2,3, 0,3,4, 0,4,1,
                5,2,1, 5,3,2, 5,4,3, 5,1,4
            };
            var norms = new List<Vector3>(verts.Count);
            var uvs = new List<Vector2>(verts.Count);
            for (int i = 0; i < verts.Count; i++)
            {
                norms.Add(verts[i].normalized);
                uvs.Add(new Vector2(0.5f + verts[i].x * 0.5f / radius, 0.5f + verts[i].z * 0.5f / radius));
            }
            return Finish("GRK30_Octahedron", verts, norms, uvs, tris, sink, recalcNormals: true);
        }

        public static Mesh SoftDisc(float radius, int segments = 24, float lip = 0.08f, List<Mesh> sink = null)
        {
            segments = Mathf.Clamp(segments, 8, 48);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            verts.Add(Vector3.zero);
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float r = radius * (1f - lip * 0.15f);
                verts.Add(new Vector3(c * r, 0f, s * r));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(c * 0.5f + 0.5f, s * 0.5f + 0.5f));
            }
            for (int i = 1; i <= segments; i++)
            {
                tris.Add(0); tris.Add(i); tris.Add(i + 1);
            }
            return Finish("GRK30_SoftDisc", verts, norms, uvs, tris, sink);
        }

        public static Mesh BowLoop(float majorR, float tubeR, int majorSeg = 14, int tubeSeg = 6, List<Mesh> sink = null)
        {
            majorSeg = Mathf.Clamp(majorSeg, 8, 24);
            tubeSeg = Mathf.Clamp(tubeSeg, 4, 12);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= majorSeg; i++)
            {
                float u = i / (float)majorSeg;
                float a = u * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(a) * majorR, Mathf.Sin(a) * majorR, 0f);
                Vector3 T = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
                Vector3 N = center.normalized;
                Vector3 B = Vector3.Cross(T, N).normalized;
                for (int j = 0; j <= tubeSeg; j++)
                {
                    float v = j / (float)tubeSeg;
                    float b = v * Mathf.PI * 2f;
                    Vector3 n = (N * Mathf.Cos(b) + B * Mathf.Sin(b)).normalized;
                    verts.Add(center + n * tubeR);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }
            int stride = tubeSeg + 1;
            for (int i = 0; i < majorSeg; i++)
            for (int j = 0; j < tubeSeg; j++)
            {
                int i0 = i * stride + j;
                int i1 = i0 + stride;
                tris.Add(i0); tris.Add(i1); tris.Add(i0 + 1);
                tris.Add(i0 + 1); tris.Add(i1); tris.Add(i1 + 1);
            }
            return Finish("GRK30_BowLoop", verts, norms, uvs, tris, sink);
        }

        static Mesh Finish(string name, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, List<Mesh> sink, bool recalcNormals = false)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (recalcNormals) mesh.RecalculateNormals();
            sink?.Add(mesh);
            return mesh;
        }
    }
}
