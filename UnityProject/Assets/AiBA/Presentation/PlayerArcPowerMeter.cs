using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// 1:1 high-res anti-aliased SDF Bezier port of Web index.html #playerPower SVG:
    /// - Exact viewBox="0 0 78 124", path M30 112 C67 88 72 36 46 12, rim M22 115 C60 89 66 36 40 9
    /// - NBA 2K / Web visibility rule: ONLY appears while actively charging (+ 0.38s release feedback fade),
    ///   NEVER stays permanently stuck on screen when idle!
    /// - Zero chunky dots: pixel-exact signed distance field with 4-stop Web #ppGrad
    ///   (#2e8bff -> #39d3ff -> #ffd23f -> #ff4040), #42ff57 sweet band, and subtle white inner rim.
    /// </summary>
    public static class PlayerArcPowerMeter
    {
        private const int TexW = 156;
        private const int TexH = 248;
        private const float ReleaseHoldSeconds = 0.38f;

        private static Texture2D trackAndRimTex;
        private static Texture2D sweetTex;
        private static Texture2D fillTex;

        private static float[,] distGrid;
        private static float[,] tGrid;

        private static float cachedSweetLow = -1f;
        private static float cachedSweetHigh = -1f;
        private static float cachedPower01 = -1f;

        private static bool wasCharging;
        private static float lastReleaseTime = -10f;
        private static float lastReleasePower;

        public static void Draw(
            Rect safeGui,
            float scale,
            float power01,
            bool charging,
            float idealPower01,
            float sweetHalfWidth01,
            Vector3 shooterWorldPos,
            bool isFirstPerson)
        {
            float now = Time.unscaledTime;
            if (charging)
            {
                wasCharging = true;
                lastReleasePower = power01;
            }
            else if (wasCharging)
            {
                wasCharging = false;
                lastReleaseTime = now;
            }

            // NBA 2K / Web rule: hide completely when idle (not charging and outside 0.38s release fade)
            float releaseAge = now - lastReleaseTime;
            bool inReleaseFade = !charging && releaseAge >= 0f && releaseAge < ReleaseHoldSeconds && lastReleasePower > 0.02f;
            if (!charging && !inReleaseFade) return;

            float displayPower = charging ? Mathf.Clamp01(power01) : lastReleasePower;
            float fadeAlpha = charging ? 0.92f : Mathf.Lerp(0.92f, 0f, releaseAge / ReleaseHoldSeconds);

            EnsureCurveField();

            float coreLow = Mathf.Clamp01(idealPower01 - sweetHalfWidth01 * 0.55f);
            float coreHigh = Mathf.Clamp01(idealPower01 + sweetHalfWidth01 * 0.55f);
            UpdateSweetTexture(coreLow, coreHigh);
            UpdateFillTexture(displayPower);

            // Web styles.css:64: #playerPower width:78px, height:124px anchored beside shooter's right shoulder
            float drawW = 78f * scale;
            float drawH = 124f * scale;
            Vector2 center;

            Camera cam = Camera.main;
            if (!isFirstPerson && cam != null)
            {
                Vector3 anchorWorld = shooterWorldPos + Vector3.up * 1.48f;
                Vector3 sp = cam.WorldToScreenPoint(anchorWorld);
                if (sp.z > 0.5f)
                {
                    float gx = Mathf.Clamp(sp.x + 54f * scale, safeGui.x + drawW * 0.55f, safeGui.xMax - drawW * 0.55f);
                    float gy = Mathf.Clamp(Screen.height - sp.y, safeGui.y + 110f * scale, safeGui.yMax - 110f * scale);
                    center = new Vector2(gx, gy);
                }
                else
                {
                    center = new Vector2(safeGui.xMax - drawW * 0.85f, safeGui.y + safeGui.height * 0.52f);
                }
            }
            else
            {
                center = new Vector2(safeGui.xMax - drawW * 0.78f, safeGui.y + safeGui.height * 0.50f);
            }

            Rect rect = new Rect(center.x - drawW * 0.5f, center.y - drawH * 0.5f, drawW, drawH);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fadeAlpha);
            GUI.DrawTexture(rect, trackAndRimTex, ScaleMode.StretchToFill, true);
            GUI.DrawTexture(rect, sweetTex, ScaleMode.StretchToFill, true);
            if (displayPower > 0.005f)
                GUI.DrawTexture(rect, fillTex, ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        private static void EnsureCurveField()
        {
            if (trackAndRimTex != null) return;

            // Sample exact Web SVG cubic Bezier M30 112 C67 88 72 36 46 12 (in 78x124 viewBox)
            const int samples = 96;
            Vector2[] mainPts = new Vector2[samples + 1];
            float[] mainCumLen = new float[samples + 1];
            Vector2 p0 = new Vector2(30f, 112f), p1 = new Vector2(67f, 88f), p2 = new Vector2(72f, 36f), p3 = new Vector2(46f, 12f);
            for (int i = 0; i <= samples; i++)
            {
                float u = i / (float)samples;
                mainPts[i] = EvalCubic(p0, p1, p2, p3, u);
                mainCumLen[i] = i == 0 ? 0f : mainCumLen[i - 1] + Vector2.Distance(mainPts[i - 1], mainPts[i]);
            }
            float totalLen = Mathf.Max(1e-4f, mainCumLen[samples]);

            // Inner specular rim M22 115 C60 89 66 36 40 9
            Vector2[] rimPts = new Vector2[samples + 1];
            Vector2 r0 = new Vector2(22f, 115f), r1 = new Vector2(60f, 89f), r2 = new Vector2(66f, 36f), r3 = new Vector2(40f, 9f);
            for (int i = 0; i <= samples; i++)
                rimPts[i] = EvalCubic(r0, r1, r2, r3, i / (float)samples);

            distGrid = new float[TexW, TexH];
            tGrid = new float[TexW, TexH];

            trackAndRimTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            sweetTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            fillTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

            var trackPx = new Color[TexW * TexH];
            const float halfTrack = 3.3f; // stroke-width: 6.6 in 78x124 SVG
            const float halfRim = 0.65f;  // stroke-width: 1.1 in 78x124 SVG

            for (int py = 0; py < TexH; py++)
            {
                // Unity Texture2D y=0 is bottom -> SVG y=124 is bottom, y=0 is top
                float svgY = (1f - (py / (float)(TexH - 1))) * 124f;
                for (int px = 0; px < TexW; px++)
                {
                    float svgX = (px / (float)(TexW - 1)) * 78f;
                    Vector2 q = new Vector2(svgX, svgY);

                    FindClosestOnPolyline(q, mainPts, mainCumLen, totalLen, out float dMain, out float tMain);
                    distGrid[px, py] = dMain;
                    tGrid[px, py] = tMain;

                    FindClosestOnPolyline(q, rimPts, mainCumLen, totalLen, out float dRim, out _);

                    // Soft dark drop shadow (offset 0, +2.5 in SVG)
                    FindClosestOnPolyline(q - new Vector2(0f, 2.2f), mainPts, mainCumLen, totalLen, out float dShad, out _);
                    float shadA = Mathf.Clamp01((halfTrack + 1.4f - dShad) / 2.0f) * 0.44f;

                    float trackA = Mathf.Clamp01((halfTrack + 0.45f - dMain) / 0.9f) * 0.72f;
                    float rimA = Mathf.Clamp01((halfRim + 0.40f - dRim) / 0.8f) * 0.42f;

                    Color col = new Color(0f, 0f, 0f, shadA);
                    col = AlphaBlend(col, new Color(0.043f, 0.063f, 0.110f, trackA));
                    col = AlphaBlend(col, new Color(1f, 1f, 1f, rimA));
                    trackPx[py * TexW + px] = col;
                }
            }
            trackAndRimTex.SetPixels(trackPx);
            trackAndRimTex.Apply();
        }

        private static void UpdateSweetTexture(float low, float high)
        {
            if (Mathf.Abs(low - cachedSweetLow) < 0.002f && Mathf.Abs(high - cachedSweetHigh) < 0.002f) return;
            cachedSweetLow = low;
            cachedSweetHigh = high;

            var px = new Color[TexW * TexH];
            const float halfSweet = 2.65f; // stroke-width: 5.2 in 78x124 SVG
            for (int y = 0; y < TexH; y++)
            {
                for (int x = 0; x < TexW; x++)
                {
                    float t = tGrid[x, y];
                    if (t < low - 0.015f || t > high + 0.015f) { px[y * TexW + x] = Color.clear; continue; }
                    float d = distGrid[x, y];
                    float edge = Mathf.Clamp01((halfSweet + 0.4f - d) / 0.8f);
                    float cap = Mathf.Clamp01(Mathf.Min(t - low, high - t) / 0.012f + 0.5f);
                    float a = edge * cap * 0.86f;
                    px[y * TexW + x] = a > 0.002f ? new Color(0.259f, 1.0f, 0.341f, a) : Color.clear;
                }
            }
            sweetTex.SetPixels(px);
            sweetTex.Apply();
        }

        private static void UpdateFillTexture(float power01)
        {
            if (Mathf.Abs(power01 - cachedPower01) < 0.004f) return;
            cachedPower01 = power01;

            var px = new Color[TexW * TexH];
            const float halfFill = 2.55f; // stroke-width: 5.1 in 78x124 SVG
            for (int y = 0; y < TexH; y++)
            {
                for (int x = 0; x < TexW; x++)
                {
                    float t = tGrid[x, y];
                    if (t > power01 + 0.015f) { px[y * TexW + x] = Color.clear; continue; }
                    float d = distGrid[x, y];
                    float edge = Mathf.Clamp01((halfFill + 0.4f - d) / 0.8f);
                    float cap = Mathf.Clamp01((power01 - t) / 0.012f + 0.5f);
                    float a = edge * cap * 0.88f;
                    if (a <= 0.002f) { px[y * TexW + x] = Color.clear; continue; }
                    px[y * TexW + x] = SampleWebPowerGradient(t, a);
                }
            }
            fillTex.SetPixels(px);
            fillTex.Apply();
        }

        private static Color SampleWebPowerGradient(float u, float alpha)
        {
            // Exact Web index.html #ppGrad: 0% #2e8bff, 55% #39d3ff, 78% #ffd23f, 100% #ff4040
            Color c0 = new Color(0.180f, 0.545f, 1.000f, alpha);
            Color c1 = new Color(0.224f, 0.827f, 1.000f, alpha);
            Color c2 = new Color(1.000f, 0.824f, 0.247f, alpha);
            Color c3 = new Color(1.000f, 0.251f, 0.251f, alpha);
            if (u <= 0.55f) return Color.Lerp(c0, c1, u / 0.55f);
            if (u <= 0.78f) return Color.Lerp(c1, c2, (u - 0.55f) / 0.23f);
            return Color.Lerp(c2, c3, Mathf.Clamp01((u - 0.78f) / 0.22f));
        }

        private static Vector2 EvalCubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        private static void FindClosestOnPolyline(Vector2 q, Vector2[] pts, float[] cumLen, float totalLen, out float minDist, out float bestT)
        {
            float bestSq = float.MaxValue;
            bestT = 0f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                Vector2 ab = b - a;
                float sq = ab.sqrMagnitude;
                float s = sq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / sq) : 0f;
                Vector2 proj = a + ab * s;
                float dSq = (q - proj).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    float segLen = cumLen[i + 1] - cumLen[i];
                    bestT = (cumLen[i] + segLen * s) / totalLen;
                }
            }
            minDist = Mathf.Sqrt(bestSq);
        }

        private static Color AlphaBlend(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 1e-5f) return Color.clear;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }
    }
}
