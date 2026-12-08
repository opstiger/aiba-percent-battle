using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// 矢量字形的程序化光栅化器（SDF 风格 4x4 超采样抗锯齿）。
    ///
    /// 存在理由：Unity 侧只打包了静态 CJK TTF，字形表里没有 U+25B6(▶) / U+2699(⚙) /
    /// U+21BB(↻) / U+2302(⌂) / U+1F525(🔥) 等符号，IMGUI 直接用系统字体渲染会得到空心方框 □。
    /// 这里不依赖任何系统字体或 emoji 字体，用几何轮廓逐像素生成 alpha 贴图，保证
    /// iOS 真机 / iOS 模拟器 / Editor 三处渲染完全一致且永不出现 □。
    /// 贴图按 (glyph, size) 缓存，只在首帧生成一次。
    /// </summary>
    public static class AiBAVectorGlyphs
    {
        public enum Glyph
        {
            None = 0,
            Play,      // ▶  U+25B6
            Gear,      // ⚙  U+2699
            Restart,   // ↻  U+21BB
            Home,      // ⌂  U+2302
            Flame      // 🔥 U+1F525
        }

        private const int BakeSize = 64;      // 烘焙分辨率
        private const int SuperSample = 4;    // 每轴 4 次超采样 → 16 样本/像素

        private static readonly System.Collections.Generic.Dictionary<int, Texture2D> Cache =
            new System.Collections.Generic.Dictionary<int, Texture2D>();

        /// <summary>白色 alpha 贴图（RGB 全 1，覆盖率写在 A 通道）。</summary>
        public static Texture2D GetTexture(Glyph glyph)
        {
            int key = (int)glyph;
            if (Cache.TryGetValue(key, out Texture2D cached) && cached != null) return cached;

            Texture2D tex = Bake(glyph, BakeSize);
            Cache[key] = tex;
            return tex;
        }

        /// <summary>在 rect 内绘制矢量字形。color 走 GUI.color 着色。</summary>
        public static void Draw(Rect rect, Glyph glyph, Color color)
        {
            if (glyph == Glyph.None) return;
            Texture2D tex = GetTexture(glyph);
            if (tex == null) return;

            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
            GUI.color = prev;
        }

        /// <summary>以 center 为中心、边长 size 绘制。</summary>
        public static void DrawCentered(Vector2 center, float size, Glyph glyph, Color color)
        {
            Draw(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), glyph, color);
        }

        /* --------------------------------------------------------------- bake */

        private static Texture2D Bake(Glyph glyph, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = "AiBAVectorGlyph_" + glyph
            };

            var pixels = new Color32[size * size];
            float inv = 1f / size;
            float sampleStep = inv / SuperSample;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < SuperSample; sy++)
                    {
                        for (int sx = 0; sx < SuperSample; sx++)
                        {
                            // 归一化到 [-1,1]，y 向上
                            float u = ((x + (sx + 0.5f) * sampleStep / inv) * inv) * 2f - 1f;
                            float v = ((y + (sy + 0.5f) * sampleStep / inv) * inv) * 2f - 1f;
                            if (Cover(glyph, u, v)) inside++;
                        }
                    }

                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(inside / (float)(SuperSample * SuperSample) * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /* ------------------------------------------------------------- shapes */

        /// <summary>uv ∈ [-1,1]²（v 向上）是否落在字形实心区域。</summary>
        private static bool Cover(Glyph glyph, float u, float v)
        {
            switch (glyph)
            {
                case Glyph.Play: return PlayCover(u, v);
                case Glyph.Gear: return GearCover(u, v);
                case Glyph.Restart: return RestartCover(u, v);
                case Glyph.Home: return HomeCover(u, v);
                case Glyph.Flame: return FlameCover(u, v);
                default: return false;
            }
        }

        // ▶ 等腰三角：左边竖直，顶点朝右
        private static bool PlayCover(float u, float v)
        {
            float x = (u + 1f) * 0.5f;   // 0..1，右为 +x
            float y = (v + 1f) * 0.5f;
            const float left = 0.24f;
            const float apexX = 0.86f;
            const float halfH = 0.38f;
            float dyNorm = Mathf.Abs(y - 0.5f) / halfH;
            if (dyNorm > 1f) return false;
            float maxX = left + (apexX - left) * (1f - dyNorm);
            return x >= left && x <= maxX;
        }

        // ⚙ 齿轮：外圈 8 齿 + 内圈实心环 + 中心孔
        private static bool GearCover(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float ang = Mathf.Atan2(v, u);
            const int teeth = 8;
            float sector = Mathf.PI * 2f / teeth;
            float phase = Mathf.Repeat(ang + Mathf.PI, sector) - sector * 0.5f;
            float toothNorm = Mathf.Abs(phase) / (sector * 0.5f);      // 0 齿中 → 1 齿谷
            float outer = Mathf.Lerp(0.94f, 0.70f, Mathf.SmoothStep(0f, 1f, toothNorm));
            if (r > outer) return false;
            if (r < 0.30f) return false;      // 中心孔
            return true;
        }

        // ↻ 逆时针重开：3/4 圆环 + 末端箭头
        private static bool RestartCover(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float ang = Mathf.Atan2(v, u);          // -π..π
            const float rIn = 0.52f, rOut = 0.80f;
            if (r >= rIn && r <= rOut)
            {
                // 缺口区间：右上 40°
                float deg = ang * Mathf.Rad2Deg;
                if (deg > 18f && deg < 66f) return false;
                return true;
            }
            // 箭头：缺口上方偏右的三角
            float ax = (u - 0.18f) / 0.30f;
            float ay = (v - 0.62f) / 0.30f;
            return (Mathf.Abs(ax) + Mathf.Abs(ay)) <= 1f;
        }

        // ⌂ 房子：屋顶三角 + 方形屋身 + 门洞
        private static bool HomeCover(float u, float v)
        {
            float x = (u + 1f) * 0.5f;
            float y = (v + 1f) * 0.5f;

            // 屋顶：y 0.50 → 0.92，宽度线性收窄
            if (y >= 0.50f && y <= 0.92f)
            {
                float t = (y - 0.50f) / 0.42f;
                float halfW = Mathf.Lerp(0.50f, 0f, t);
                bool inRoof = Mathf.Abs(x - 0.5f) <= halfW;
                // 屋顶下沿做轻微外挑
                if (Mathf.Abs(x - 0.5f) <= 0.50f && y < 0.55f && Mathf.Abs(x - 0.5f) <= 0.5f)
                    inRoof = inRoof || Mathf.Abs(x - 0.5f) <= 0.50f;
                if (!inRoof) return false;
                // 屋顶内部挖空下半部分留给屋身轮廓（保持实心更稳）
                return true;
            }

            // 屋身：0.12 → 0.52
            if (y >= 0.12f && y <= 0.52f)
            {
                bool body = Mathf.Abs(x - 0.5f) <= 0.34f;
                if (!body) return false;
                // 门洞
                bool door = Mathf.Abs(x - 0.5f) <= 0.11f && y >= 0.12f && y <= 0.34f;
                return !door;
            }

            return false;
        }

        // 🔥 火焰：泪滴外形 + 顶部尖 + 底部圆 + 内部镂空内焰
        private static bool FlameCover(float u, float v)
        {
            float x = (u + 1f) * 0.5f;
            float y = (v + 1f) * 0.5f;

            // 外焰轮廓：底部圆腹（椭圆）与上部尖瓣分别判定，取并
            bool belly = FlameEllipse(x, y, 0.50f, 0.32f, 0.34f, 0.32f, 0f);
            if (y > 0.34f)
            {
                // 上瓣：向上收窄并向右微弯
                float t = Mathf.Clamp01((y - 0.34f) / 0.62f);
                float centerX = 0.50f + 0.12f * Mathf.Sin(t * Mathf.PI * 0.9f);
                float halfW = Mathf.Lerp(0.34f, 0.015f, Mathf.Pow(t, 0.72f));
                belly = belly || Mathf.Abs(x - centerX) <= halfW;
            }
            if (!belly) return false;

            // 内焰镂空（让火焰有层次，避免纯色团块）
            bool inner = FlameEllipse(x, y, 0.50f, 0.30f, 0.16f, 0.19f, 0f);
            if (y > 0.30f)
            {
                float t = Mathf.Clamp01((y - 0.30f) / 0.42f);
                float halfW = Mathf.Lerp(0.16f, 0.01f, Mathf.Pow(t, 0.7f));
                inner = inner || Mathf.Abs(x - 0.50f) <= halfW;
            }
            return !inner;
        }

        private static bool FlameEllipse(float x, float y, float cx, float cy, float rx, float ry, float rot)
        {
            float dx = x - cx;
            float dy = y - cy;
            return (dx * dx) / (rx * rx) + (dy * dy) / (ry * ry) <= 1f;
        }
    }
}
