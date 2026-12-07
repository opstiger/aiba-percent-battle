using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// S8-2: 1:1 Web src/share.js + 5-axis radar scorecard generator (1080x1920 portrait PNG)
    /// and in-app share preview overlay with local PNG export and iOS UIActivityViewController share sheet.
    /// </summary>
    public static class ShareCardPosterGenerator
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void AibaShareSheet_PresentImage(string imagePathUtf8, string textUtf8);
#endif

        public static void PresentNativeShareSheet(string imagePath, string shareText)
        {
#if UNITY_IOS && !UNITY_EDITOR
            AibaShareSheet_PresentImage(imagePath ?? string.Empty, shareText ?? string.Empty);
#else
            Debug.Log($"[AiBA-Share] Native share sheet simulated: path={imagePath}, text={shareText}");
#endif
        }
        public struct ShareCardData
        {
            public string ModeTitle;
            public string VenueName;
            public string PlayerName;
            public int Score;
            public int Makes;
            public int Attempts;
            public int BestStreak;
            public string RankLetter;
            public string RankTitle;
            public float[] FiveAxis01; // Power, Arc, SweetSpot, Streak, Clutch
        }

        public static string ShooterTitle(int score, int bestStreak)
        {
            if (score >= 100) return bestStreak >= 8 ? "三分雨制造机" : "球馆狠人";
            if (score >= 80) return "街区神射手";
            if (score >= 60) return "街头小队长";
            if (score >= 40) return "篮球初学者";
            if (score >= 20) return "加练新兵";
            return "新兵蛋子";
        }

        public static bool ExportPosterPng(ShareCardData data, out Texture2D previewTex, out string savedPath)
        {
            previewTex = GeneratePosterTexture(data, 1080, 1920);
            savedPath = string.Empty;
            if (previewTex == null) return false;
            try
            {
                string fileName = $"aiba-share-{DateTime.UtcNow:yyyyMMdd-HHmmss}.png";
                savedPath = Path.Combine(Application.persistentDataPath, fileName);
                byte[] bytes = previewTex.EncodeToPNG();
                if (bytes != null && bytes.Length > 0)
                {
                    File.WriteAllBytes(savedPath, bytes);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AiBA-Share] PNG export failed: {ex.Message}");
            }
            return false;
        }

        public static Texture2D GeneratePosterTexture(ShareCardData data, int width = 1080, int height = 1920)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[width * height];

            // 1. Cyber background gradient #0a0c18 (top) -> #101426 (bottom) + 24px subtle grid (Web share.js:37-42)
            Color topCol = new Color(0.039f, 0.047f, 0.094f, 1f);
            Color botCol = new Color(0.063f, 0.078f, 0.149f, 1f);
            for (int y = 0; y < height; y++)
            {
                float ny = 1f - y / (float)(height - 1); // 0 top, 1 bottom
                Color row = Color.Lerp(topCol, botCol, ny);
                bool hGrid = (y % 40) == 0;
                for (int x = 0; x < width; x++)
                {
                    bool vGrid = (x % 40) == 0;
                    Color c = (hGrid || vGrid) ? Color.Lerp(row, Color.white, 0.045f) : row;
                    px[y * width + x] = c;
                }
            }

            // 2. Top basketball emblem (center: width/2, top-down y=156, r=72) — Web share.js:44-48
            DrawBasketballIcon(px, width, height, width * 0.5f, height - 156f, 72f);

            // 3. Stats & Title framed panels matching Web share.js:71-88
            DrawFramedPanel(px, width, height, 68, height - 1315, width - 136, 360,
                new Color(0.118f, 0.165f, 0.275f, 0.52f), new Color(1f, 0.824f, 0.247f, 0.42f), 3);
            DrawFramedPanel(px, width, height, 68, height - 1660, width - 136, 150,
                new Color(0.078f, 0.157f, 0.282f, 0.34f), new Color(0.290f, 0.639f, 1f, 0.85f), 3);

            // 4. 5-Axis Radar Pentagon in middle upper card (sized cleanly to avoid Rank/Stat overlap)
            float[] axes = (data.FiveAxis01 != null && data.FiveAxis01.Length == 5)
                ? data.FiveAxis01
                : new[] { 0.82f, 0.74f, 0.88f, 0.65f, 0.79f };
            DrawFiveAxisRadar(px, width, height, width * 0.5f, height - 775f, 128f, axes);

            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        public static void DrawSharePreviewModal(
            Rect safeGui,
            float scale,
            Texture2D posterTex,
            ShareCardPosterGenerator.ShareCardData data,
            string savedPath,
            Action onClose)
        {
            WebParityHudRenderer.FillRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.015f, 0.03f, 0.90f));

            float maxW = Mathf.Min(safeGui.width - 28f * scale, 344f * scale);
            float cardW = maxW;
            float cardH = Mathf.Min(safeGui.height - 84f * scale, cardW * (1920f / 1080f));
            cardW = cardH * (1080f / 1920f);

            Rect card = new Rect(safeGui.center.x - cardW * 0.5f, safeGui.y + 14f * scale, cardW, cardH);
            if (posterTex != null)
            {
                GUI.DrawTexture(card, posterTex, ScaleMode.StretchToFill);
            }
            else
            {
                WebParityHudRenderer.DrawBorderedBox(card, new Color(0.04f, 0.05f, 0.09f, 0.98f), WebParityHudRenderer.Gold, 2f);
            }

            float cs = cardW / 340f;
            var titleSt = MakeCenterStyle(17f * cs, WebParityHudRenderer.Gold);
            WebParityHudRenderer.DrawShadowLabel(new Rect(card.x, card.y + cardH * 0.145f, cardW, 24f * cs), "aiBA 百分大战", titleSt, 2f);
            var subSt = MakeCenterStyle(10f * cs, new Color(0.86f, 0.90f, 0.96f));
            GUI.Label(new Rect(card.x, card.y + cardH * 0.185f, cardW, 18f * cs),
                $"{data.ModeTitle} · {data.VenueName}", subSt);

            var heroScoreSt = MakeCenterStyle(42f * cs, WebParityHudRenderer.Gold);
            WebParityHudRenderer.DrawShadowLabel(new Rect(card.x, card.y + cardH * 0.215f, cardW, 46f * cs),
                $"{data.Score} PTS", heroScoreSt, 3f);

            var rankBadgeSt = MakeCenterStyle(10.5f * cs, new Color(0.494f, 0.906f, 1f));
            GUI.Label(new Rect(card.x, card.y + cardH * 0.276f, cardW, 18f * cs),
                $"RANK {data.RankLetter} · {data.RankTitle}", rankBadgeSt);

            // Five-axis labels around radar (radar center ~0.404 of poster height)
            var axisLbl = MakeCenterStyle(9f * cs, new Color(0.75f, 0.85f, 0.96f));
            GUI.Label(new Rect(card.x + cardW * 0.34f, card.y + cardH * 0.312f, cardW * 0.32f, 14f * cs), "力量爆发", axisLbl);
            GUI.Label(new Rect(card.x + cardW * 0.68f, card.y + cardH * 0.375f, cardW * 0.26f, 14f * cs), "弧度控制", axisLbl);
            GUI.Label(new Rect(card.x + cardW * 0.06f, card.y + cardH * 0.375f, cardW * 0.26f, 14f * cs), "压哨关键", axisLbl);
            GUI.Label(new Rect(card.x + cardW * 0.59f, card.y + cardH * 0.468f, cardW * 0.30f, 14f * cs), "甜区稳定", axisLbl);
            GUI.Label(new Rect(card.x + cardW * 0.11f, card.y + cardH * 0.468f, cardW * 0.30f, 14f * cs), "热手连中", axisLbl);

            // Stats rows comfortably inside gold-bordered panel (0.497 .. 0.685)
            float acc = data.Attempts > 0 ? data.Makes * 100f / data.Attempts : 0f;
            DrawPosterStatRow(card, cs, cardH * 0.514f, "射手身份", data.PlayerName);
            DrawPosterStatRow(card, cs, cardH * 0.556f, "投篮命中", $"{data.Makes}/{data.Attempts} ({acc:F0}%)");
            DrawPosterStatRow(card, cs, cardH * 0.598f, "最高连中", $"x{data.BestStreak}");
            DrawPosterStatRow(card, cs, cardH * 0.640f, "官方认证", "1080×1920 战报");

            // Title badge banner
            string stTitle = string.IsNullOrEmpty(data.RankTitle) ? ShooterTitle(data.Score, data.BestStreak) : data.RankTitle;
            var bannerMain = MakeCenterStyle(13.5f * cs, WebParityHudRenderer.Gold);
            WebParityHudRenderer.DrawShadowLabel(new Rect(card.x + 22f * cs, card.y + cardH * 0.80f, cardW - 44f * cs, 22f * cs),
                $"本场称号 · 「{stTitle}」", bannerMain, 1.5f);
            var bannerSub = MakeCenterStyle(9.5f * cs, new Color(0.85f, 0.96f, 1f));
            GUI.Label(new Rect(card.x + 22f * cs, card.y + cardH * 0.835f, cardW - 44f * cs, 16f * cs),
                "下一场，换你接管最后一投。", bannerSub);

            var toastSt = MakeCenterStyle(11f * scale, WebParityHudRenderer.NeonGreen);
            string toast = string.IsNullOrEmpty(savedPath)
                ? "战报已生成 · 1080×1920 PNG"
                : $"战报已保存 ({Path.GetFileName(savedPath)}) · 发到朋友圈吧!";
            WebParityHudRenderer.DrawShadowLabel(new Rect(safeGui.x + 12f * scale, card.yMax + 8f * scale, safeGui.width - 24f * scale, 20f * scale),
                toast, toastSt, 1.5f);

            float btnGap = 10f * scale;
            float btnW = Mathf.Min(154f * scale, (safeGui.width - 42f * scale) * 0.5f);
            float btnY = card.yMax + 30f * scale;
            Rect shareBtn = new Rect(safeGui.center.x - btnW - btnGap * 0.5f, btnY, btnW, 38f * scale);
            WebParityHudRenderer.DrawBorderedBox(shareBtn, new Color(0.11f, 0.14f, 0.08f, 0.96f), WebParityHudRenderer.NeonGreen, 1.5f * scale);
            WebParityHudRenderer.DrawShadowLabel(shareBtn, "系统分享 / 存图", MakeCenterStyle(12.5f * scale, WebParityHudRenderer.NeonGreen), 1.5f * scale);
            if (GUI.Button(shareBtn, GUIContent.none, GUIStyle.none))
            {
                string shareText = $"aiBA 百分大战 · {data.Score}分 拿下「{stTitle}」({data.Makes}/{data.Attempts})";
                PresentNativeShareSheet(savedPath, shareText);
            }

            Rect closeBtn = new Rect(safeGui.center.x + btnGap * 0.5f, btnY, btnW, 38f * scale);
            WebParityHudRenderer.DrawBorderedBox(closeBtn, new Color(0.075f, 0.098f, 0.145f, 0.96f), WebParityHudRenderer.Gold, 1.5f * scale);
            WebParityHudRenderer.DrawShadowLabel(closeBtn, "关闭战报", MakeCenterStyle(12.5f * scale, WebParityHudRenderer.Gold), 1.5f * scale);
            if (GUI.Button(closeBtn, GUIContent.none, GUIStyle.none))
                onClose?.Invoke();
        }

        private static void DrawPosterStatRow(Rect card, float cs, float yOffset, string key, string val)
        {
            var left = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11.5f * cs),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };
            var right = new GUIStyle(left)
            {
                fontSize = Mathf.RoundToInt(13f * cs),
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = WebParityHudRenderer.Gold }
            };
            Font f = WebParityHudRenderer.GetCjkFont();
            if (f != null) { left.font = f; right.font = f; }
            float padX = card.width * 0.11f;
            GUI.Label(new Rect(card.x + padX, card.y + yOffset, card.width * 0.45f, 22f * cs), key, left);
            GUI.Label(new Rect(card.xMax - padX - card.width * 0.48f, card.y + yOffset, card.width * 0.48f, 22f * cs), val, right);
        }

        private static GUIStyle MakeCenterStyle(float size, Color color)
        {
            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(8, Mathf.RoundToInt(size)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = color }
            };
            Font f = WebParityHudRenderer.GetCjkFont();
            if (f != null) st.font = f;
            return st;
        }

        private static void DrawBasketballIcon(Color32[] px, int w, int h, float cx, float cy, float radius)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 4));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 4));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 4));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 4));
            Color orange = new Color(0.910f, 0.467f, 0.118f, 1f);
            Color seam = new Color(0.122f, 0.075f, 0.039f, 1f);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > radius + 1.5f) continue;
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    bool isSeam = Mathf.Abs(dist - radius + 2.5f) < 3f || Mathf.Abs(dx) < 2.5f || Mathf.Abs(dy) < 2.5f;
                    Color baseCol = px[y * w + x];
                    Color ballCol = isSeam ? seam : Color.Lerp(orange * 1.15f, orange * 0.72f, Mathf.Clamp01((-dx + -dy) / (radius * 2f) + 0.45f));
                    px[y * w + x] = Color.Lerp(baseCol, ballCol, alpha);
                }
            }
        }

        private static void DrawFramedPanel(Color32[] px, int w, int h, int rx, int ry, int rw, int rh, Color fill, Color border, int thickness)
        {
            int x0 = Mathf.Clamp(rx, 0, w - 1);
            int x1 = Mathf.Clamp(rx + rw, 0, w - 1);
            int y0 = Mathf.Clamp(ry, 0, h - 1);
            int y1 = Mathf.Clamp(ry + rh, 0, h - 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    bool isBorder = (x - x0 < thickness) || (x1 - x < thickness) || (y - y0 < thickness) || (y1 - y < thickness);
                    Color dst = px[y * w + x];
                    Color src = isBorder ? border : fill;
                    px[y * w + x] = Color.Lerp(dst, new Color(src.r, src.g, src.b, 1f), src.a);
                }
            }
        }

        private static void DrawFiveAxisRadar(Color32[] px, int w, int h, float cx, float cy, float maxR, float[] values)
        {
            var pts = new Vector2[5];
            for (int i = 0; i < 5; i++)
            {
                float ang = Mathf.PI * 0.5f - i * (Mathf.PI * 2f / 5f);
                float r = maxR * Mathf.Clamp(values[i], 0.18f, 1f);
                pts[i] = new Vector2(cx + Mathf.Cos(ang) * r, cy + Mathf.Sin(ang) * r);
            }

            // Concentric guide rings
            for (int ring = 1; ring <= 4; ring++)
            {
                float rr = maxR * (ring / 4f);
                var rPts = new Vector2[5];
                for (int i = 0; i < 5; i++)
                {
                    float ang = Mathf.PI * 0.5f - i * (Mathf.PI * 2f / 5f);
                    rPts[i] = new Vector2(cx + Mathf.Cos(ang) * rr, cy + Mathf.Sin(ang) * rr);
                }
                for (int i = 0; i < 5; i++)
                    DrawLine(px, w, h, rPts[i], rPts[(i + 1) % 5], new Color(0.55f, 0.72f, 0.92f, 0.25f), 2f);
            }

            // Fill pentagon
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - maxR - 4));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + maxR + 4));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - maxR - 4));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + maxR + 4));
            Color polyFill = new Color(1f, 0.824f, 0.247f, 0.28f);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (PointInPoly(new Vector2(x, y), pts))
                    {
                        Color dst = px[y * w + x];
                        px[y * w + x] = Color.Lerp(dst, new Color(polyFill.r, polyFill.g, polyFill.b, 1f), polyFill.a);
                    }
                }
            }

            // Gold pentagon border + vertices
            for (int i = 0; i < 5; i++)
                DrawLine(px, w, h, pts[i], pts[(i + 1) % 5], new Color(1f, 0.824f, 0.247f, 0.96f), 4f);
        }

        private static bool PointInPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y + 1e-6f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static void DrawLine(Color32[] px, int w, int h, Vector2 a, Vector2 b, Color col, float thickness)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) * 1.5f));
            int halfT = Mathf.Max(1, Mathf.CeilToInt(thickness * 0.5f));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                int pxCenter = Mathf.RoundToInt(p.x);
                int pyCenter = Mathf.RoundToInt(p.y);
                for (int dy = -halfT; dy <= halfT; dy++)
                {
                    int yy = pyCenter + dy;
                    if (yy < 0 || yy >= h) continue;
                    for (int dx = -halfT; dx <= halfT; dx++)
                    {
                        int xx = pxCenter + dx;
                        if (xx < 0 || xx >= w) continue;
                        Color dst = px[yy * w + xx];
                        px[yy * w + xx] = Color.Lerp(dst, new Color(col.r, col.g, col.b, 1f), col.a);
                    }
                }
            }
        }
    }
}
