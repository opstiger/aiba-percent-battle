using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Procedural Spalding-style basketball visual ported from the web material pipeline:
    /// a 64x48 seam-indented sphere plus pebbled leather albedo and relief normal map.
    /// The mesh is unit diameter. Gameplay balls are normalized to the web visual diameter
    /// (tripo-avatar.js:76 BALL_R * BALL_VIS * 2); lab callers may keep their authored scale.
    /// </summary>
    public static class BasketballFactory
    {
        public const float VisualDiameter = 0.2496f;
        public const float VisualRadius = VisualDiameter * 0.5f;

        private const int Segments = 64;
        private const int Rings = 48;
        private const float MeshRadius = 0.5f;
        private const float HalfCore = 0.0145f;
        private const float HalfBevel = 0.028f;
        private const int TexW = 512;
        private const int TexH = 256;

        private static Mesh sharedMesh;
        private static Material sharedMaterial;
        private static Vector3[] spaldingCurve;

        public static Mesh SharedMesh => sharedMesh != null ? sharedMesh : (sharedMesh = BuildMesh());
        public static Material SharedMaterial => sharedMaterial != null ? sharedMaterial : (sharedMaterial = BuildMaterial());

        /// <summary>U-LOOK-01 / EditMode: drop cached material so BuildMaterial constants reapply.</summary>
        public static void InvalidateSharedMaterial()
        {
            if (sharedMaterial != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(sharedMaterial);
                else UnityEngine.Object.DestroyImmediate(sharedMaterial);
                sharedMaterial = null;
            }
        }

        public static bool Apply(GameObject ball)
        {
            if (ball == null) return false;
            var filter = ball.GetComponent<MeshFilter>();
            var renderer = ball.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null) return false;
            filter.sharedMesh = SharedMesh;
            renderer.sharedMaterial = SharedMaterial;
            return true;
        }

        /// <summary>
        /// Upgrades every built-in sphere whose object name contains "ball".
        /// Mirrors the web runtime, where every basketball (held, flight, rack, spare)
        /// shares one seam mesh and one leather material.
        /// </summary>
        public static int UpgradeSceneBalls()
        {
            var filters = UnityEngine.Object.FindObjectsByType<MeshFilter>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            int upgraded = 0;
            foreach (var filter in filters)
            {
                if (filter == null || filter.sharedMesh == null) continue;
                if (filter.gameObject.name.IndexOf("ball", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (filter.sharedMesh == SharedMesh) continue;
                if (filter.sharedMesh.vertexCount > 600) continue;
                if (Apply(filter.gameObject))
                {
                    filter.transform.localScale = Vector3.one * VisualDiameter;
                    upgraded++;
                }
            }
            return upgraded;
        }

        private static Mesh BuildMesh()
        {
            int row = Segments + 1;
            int vertexCount = (Rings + 1) * row;
            var vertices = new Vector3[vertexCount];
            var uvs = new Vector2[vertexCount];
            var normals = new Vector3[vertexCount];

            int index = 0;
            for (int ring = 0; ring <= Rings; ring++)
            {
                float v = ring / (float)Rings;
                float phi = Mathf.PI * v;
                float y = Mathf.Cos(phi);
                float radius = Mathf.Sin(phi);
                for (int seg = 0; seg <= Segments; seg++)
                {
                    float u = seg / (float)Segments;
                    float theta = Mathf.PI * 2f * u;
                    float nx = radius * Mathf.Cos(theta);
                    float ny = y;
                    float nz = radius * Mathf.Sin(theta);
                    float length = Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (length > 1e-6f)
                    {
                        nx /= length;
                        ny /= length;
                        nz /= length;
                    }
                    else
                    {
                        nx = 0f;
                        ny = 1f;
                        nz = 0f;
                    }

                    float seamScale = 1f;
                    float distance = ChannelDistance3D(nx, ny, nz);
                    if (distance < HalfBevel)
                    {
                        float t = distance <= HalfCore
                            ? 1f
                            : 1f - (distance - HalfCore) / (HalfBevel - HalfCore);
                        t = t * t * (3f - 2f * t);
                        seamScale = 1f - 0.016f * t;
                    }

                    vertices[index] = new Vector3(nx, ny, nz) * (MeshRadius * seamScale);
                    uvs[index] = new Vector2(u, 1f - v);
                    normals[index] = new Vector3(nx, ny, nz);
                    index++;
                }
            }

            var triangles = new int[Rings * Segments * 6];
            int tri = 0;
            for (int ring = 0; ring < Rings; ring++)
            {
                for (int seg = 0; seg < Segments; seg++)
                {
                    int a = ring * row + seg;
                    int b = (ring + 1) * row + seg;
                    triangles[tri++] = a;
                    triangles[tri++] = a + 1;
                    triangles[tri++] = b;
                    triangles[tri++] = a + 1;
                    triangles[tri++] = b + 1;
                    triangles[tri++] = b;
                }
            }

            var mesh = new Mesh { name = "Basketball_Seam_64x48" };
            if (vertexCount > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.normals = normals;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float ChannelDistance3D(float nx, float ny, float nz)
        {
            Vector3[] points = SpaldingCurve;
            float minDistance = Mathf.Min(Mathf.Abs(ny), Mathf.Abs(nx));
            float bestDot = -2f;
            int bestIndex = 0;
            for (int i = 0; i < points.Length; i += 6)
            {
                float dot = nx * points[i].x + ny * points[i].y + nz * points[i].z;
                if (dot > bestDot)
                {
                    bestDot = dot;
                    bestIndex = i;
                }
            }
            int count = points.Length;
            for (int j = bestIndex - 6; j <= bestIndex + 6; j++)
            {
                int sample = ((j % count) + count) % count;
                float dot = nx * points[sample].x + ny * points[sample].y + nz * points[sample].z;
                if (dot > bestDot) bestDot = dot;
            }
            bestDot = Mathf.Clamp(bestDot, -1f, 1f);
            return Mathf.Min(minDistance, Mathf.Acos(bestDot));
        }

        private static Vector3[] SpaldingCurve
        {
            get
            {
                if (spaldingCurve != null) return spaldingCurve;
                const int samples = 720;
                const float radius = 1.5f;
                spaldingCurve = new Vector3[samples + 1];
                for (int i = 0; i <= samples; i++)
                {
                    float angle = i / (float)samples * Mathf.PI * 2f;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);
                    float lo = 0f;
                    float hi = 2f;
                    for (int step = 0; step < 24; step++)
                    {
                        float r = (lo + hi) * 0.5f;
                        float u = r * cos;
                        float v = r * sin;
                        float x = u - u * u * u / 3f + u * v * v;
                        float y = v - v * v * v / 3f + v * u * u;
                        float z = u * u - v * v;
                        if (Mathf.Sqrt(x * x + y * y + z * z) < radius) lo = r;
                        else hi = r;
                    }
                    float rf = (lo + hi) * 0.5f;
                    float uf = rf * cos;
                    float vf = rf * sin;
                    float px = uf - uf * uf * uf / 3f + uf * vf * vf;
                    float py = vf - vf * vf * vf / 3f + vf * uf * uf;
                    float pz = uf * uf - vf * vf;
                    spaldingCurve[i] = new Vector3(px, py, pz) / radius;
                }
                return spaldingCurve;
            }
        }

        private static Material BuildMaterial()
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Diffuse");
            var material = new Material(shader) { name = "BasketballLeather_Procedural" };
            var albedo = BuildAlbedo();
            var normal = BuildNormal();
            material.mainTexture = albedo;
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            // Web materials.js _ballPhysOpts: roughness 0.68 → Standard smoothness ≈ 0.32.
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.32f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.32f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                // Web bumpScale 0.0042 on height; Unity tangent normal needs a softer scale than 0.95
                // so pebble grain reads matte leather instead of chrome cratering under arena lights.
                material.SetFloat("_BumpScale", 0.42f);
                material.EnableKeyword("_NORMALMAP");
            }
            return material;
        }

        private static Texture2D BuildAlbedo()
        {
            var pixels = new Color[TexW * TexH];
            var baseColor = new Color(0.788f, 0.353f, 0.180f, 1f);
            var darkColor = new Color(0.467f, 0.208f, 0.110f, 1f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = baseColor;

            var rnd = new System.Random(0x0ba11);
            int row = 0;
            for (float y = 2f; y < TexH - 1f; y += 3.2f, row++)
            {
                for (float x = 2f + (row & 1) * 1.6f; x < TexW - 1f; x += 3.2f)
                {
                    float cx = x + ((float)rnd.NextDouble() - 0.5f) * 1.1f;
                    float cy = y + ((float)rnd.NextDouble() - 0.5f) * 1.1f;
                    float radius = 1.1f + (float)rnd.NextDouble() * 0.55f;
                    StampDisc(pixels, cx + 0.4f, cy + 0.4f, radius, darkColor, 0.30f, true);
                    StampDisc(pixels, cx - 0.3f, cy - 0.3f, radius * 0.62f, Color.white, 0.12f, true);
                }
            }

            var scratchRnd = new System.Random(0x5c0f01);
            for (int i = 0; i < 55; i++)
            {
                float sx = (float)scratchRnd.NextDouble() * TexW;
                float sy = (float)scratchRnd.NextDouble() * TexH;
                float angle = (float)scratchRnd.NextDouble() * Mathf.PI * 2f;
                float length = 10f + (float)scratchRnd.NextDouble() * 34f;
                var tint = scratchRnd.NextDouble() > 0.45 ? new Color(0.96f, 0.94f, 0.91f) : new Color(0.14f, 0.11f, 0.09f);
                float alpha = scratchRnd.NextDouble() > 0.45 ? 0.11f : 0.13f;
                for (float t = 0f; t <= 1f; t += 0.04f)
                {
                    float curve = Mathf.Sin(t * Mathf.PI) * 0.25f;
                    StampDisc(pixels, sx + Mathf.Cos(angle + curve) * length * t,
                        sy + Mathf.Sin(angle + curve) * length * t, 0.75f, tint, alpha, true);
                }
            }

            PaintSeamsAlbedo(pixels);

            var texture = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true, false)
            {
                name = "BasketballLeather_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static Texture2D BuildNormal()
        {
            var height = new float[TexW * TexH];
            var rnd = new System.Random(0x8bad);
            int row = 0;
            for (float y = 1.5f; y < TexH - 1.5f; y += 2.6f, row++)
            {
                for (float x = 1.5f + (row & 1) * 1.3f; x < TexW - 1.5f; x += 2.6f)
                {
                    float cx = x + ((float)rnd.NextDouble() - 0.5f) * 1.2f;
                    float cy = y + ((float)rnd.NextDouble() - 0.5f) * 1.2f;
                    float radius = 1.5f + (float)rnd.NextDouble() * 0.8f;
                    StampBump(height, cx, cy, radius, 0.32f);
                }
            }

            PaintSeamsHeight(height);

            var pixels = new Color[TexW * TexH];
            for (int y = 0; y < TexH; y++)
            {
                for (int x = 0; x < TexW; x++)
                {
                    float left = height[y * TexW + ((x - 1 + TexW) % TexW)];
                    float right = height[y * TexW + ((x + 1) % TexW)];
                    float down = height[Mathf.Max(0, y - 1) * TexW + x];
                    float up = height[Mathf.Min(TexH - 1, y + 1) * TexW + x];
                    float dx = (right - left) * 1.2f;
                    float dy = (up - down) * 1.2f;
                    var normal = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * TexW + x] = new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f);
                }
            }

            var texture = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true, true)
            {
                name = "BasketballLeather_Normal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static void PaintSeamsAlbedo(Color[] pixels)
        {
            var seamColor = new Color(0.055f, 0.045f, 0.040f, 1f);
            // Equator, mirroring the web |ny| channel.
            StampHorizontalSeam(pixels, 0.5f, seamColor);
            // Two meridians of the same great circle, mirroring the web |nx| channel.
            StampVerticalSeam(pixels, 0.25f, seamColor);
            StampVerticalSeam(pixels, 0.75f, seamColor);
            // Spalding panel curve.
            Vector3[] curve = SpaldingCurve;
            for (int i = 0; i < curve.Length; i += 2)
            {
                var uv = ToUv(curve[i]);
                StampSeamDisc(pixels, uv.x, uv.y, seamColor);
            }
        }

        private static void PaintSeamsHeight(float[] height)
        {
            StampHorizontalGroove(height, 0.5f);
            StampVerticalGroove(height, 0.25f);
            StampVerticalGroove(height, 0.75f);
            Vector3[] curve = SpaldingCurve;
            for (int i = 0; i < curve.Length; i += 2)
            {
                var uv = ToUv(curve[i]);
                StampGrooveDisc(height, uv.x, uv.y);
            }
        }

        private static void StampHorizontalSeam(Color[] pixels, float v, Color seam)
        {
            for (int x = 0; x < TexW; x++) StampSeamDisc(pixels, x / (float)(TexW - 1), v, seam);
        }

        private static void StampVerticalSeam(Color[] pixels, float u, Color seam)
        {
            for (int y = 0; y < TexH; y++) StampSeamDisc(pixels, u, y / (float)(TexH - 1), seam);
        }

        private static void StampHorizontalGroove(float[] height, float v)
        {
            for (int x = 0; x < TexW; x++) StampGrooveDisc(height, x / (float)(TexW - 1), v);
        }

        private static void StampVerticalGroove(float[] height, float u)
        {
            for (int y = 0; y < TexH; y++) StampGrooveDisc(height, u, y / (float)(TexH - 1));
        }

        private static void StampSeamDisc(Color[] pixels, float u, float v, Color seam)
        {
            int cx = Mathf.RoundToInt(u * (TexW - 1));
            int cy = Mathf.RoundToInt((1f - v) * (TexH - 1));
            for (int oy = -4; oy <= 4; oy++)
            {
                int y = cy + oy;
                if (y < 0 || y >= TexH) continue;
                for (int ox = -4; ox <= 4; ox++)
                {
                    float distance = Mathf.Sqrt(ox * ox + oy * oy);
                    float alpha = distance <= 1.4f
                        ? 0.92f
                        : distance <= 2.8f ? Mathf.Lerp(0.45f, 0f, (distance - 1.4f) / 1.4f) : 0f;
                    if (alpha <= 0f) continue;
                    int x = ((cx + ox) % TexW + TexW) % TexW;
                    Blend(pixels, y * TexW + x, seam, alpha);
                }
            }
        }

        private static void StampGrooveDisc(float[] height, float u, float v)
        {
            int cx = Mathf.RoundToInt(u * (TexW - 1));
            int cy = Mathf.RoundToInt((1f - v) * (TexH - 1));
            for (int oy = -3; oy <= 3; oy++)
            {
                int y = cy + oy;
                if (y < 0 || y >= TexH) continue;
                for (int ox = -3; ox <= 3; ox++)
                {
                    float distance = Mathf.Sqrt(ox * ox + oy * oy);
                    float depth = distance <= 1.3f
                        ? 0.68f
                        : distance <= 2.9f ? Mathf.Lerp(0.32f, 0f, (distance - 1.3f) / 1.6f) : 0f;
                    if (depth <= 0f) continue;
                    int x = (cx + ox + TexW) % TexW;
                    int index = y * TexW + x;
                    if (height[index] > -depth) height[index] = -depth;
                }
            }
        }

        private static void StampDisc(Color[] pixels, float cx, float cy, float radius,
            Color color, float alpha, bool wrapX)
        {
            int x0 = Mathf.FloorToInt(cx - radius);
            int x1 = Mathf.CeilToInt(cx + radius);
            int y0 = Mathf.FloorToInt(cy - radius);
            int y1 = Mathf.CeilToInt(cy + radius);
            float radiusSq = radius * radius;
            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= TexH) continue;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy > radiusSq) continue;
                    int px = wrapX ? ((x % TexW) + TexW) % TexW : x;
                    if (px < 0 || px >= TexW) continue;
                    Blend(pixels, y * TexW + px, color, alpha);
                }
            }
        }

        private static void StampBump(float[] height, float cx, float cy, float radius, float amount)
        {
            int x0 = Mathf.FloorToInt(cx - radius);
            int x1 = Mathf.CeilToInt(cx + radius);
            int y0 = Mathf.FloorToInt(cy - radius);
            int y1 = Mathf.CeilToInt(cy + radius);
            float radiusSq = radius * radius;
            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= TexH) continue;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float distanceSq = dx * dx + dy * dy;
                    if (distanceSq > radiusSq) continue;
                    float falloff = 1f - distanceSq / radiusSq;
                    height[y * TexW + x] += amount * falloff * falloff;
                }
            }
        }

        private static void Blend(Color[] pixels, int index, Color color, float alpha)
        {
            var current = pixels[index];
            pixels[index] = new Color(
                Mathf.Lerp(current.r, color.r, alpha),
                Mathf.Lerp(current.g, color.g, alpha),
                Mathf.Lerp(current.b, color.b, alpha),
                1f);
        }

        private static Vector2 ToUv(Vector3 point)
        {
            float u = Mathf.Atan2(point.z, point.x) / (Mathf.PI * 2f);
            if (u < 0f) u += 1f;
            float v = Mathf.Acos(Mathf.Clamp(point.y, -1f, 1f)) / Mathf.PI;
            return new Vector2(u, v);
        }
    }
}
