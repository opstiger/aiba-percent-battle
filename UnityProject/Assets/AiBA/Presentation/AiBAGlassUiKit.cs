using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Procedural iOS glassmorphism UI kit (rounded frosted-glass cards, specular top-edge borders,
    /// gold primary CTA pills, and 15-venue gradient thumbnail cards) with zero external package dependencies.
    /// </summary>
    public static class AiBAGlassUiKit
    {
        private static Texture2D glassCardTex;
        private static Texture2D glassPillTex;
        private static Texture2D goldButtonTex;
        private static Texture2D activePillTex;
        private static readonly Dictionary<VenuePresetKind, Texture2D> VenueThumbCache = new Dictionary<VenuePresetKind, Texture2D>();

        public static Texture2D GlassCard => glassCardTex ??= CreateRoundedGlassTex(128, 128, 22,
            new Color(0.05f, 0.08f, 0.13f, 0.84f),
            new Color(0.09f, 0.13f, 0.20f, 0.90f),
            new Color(0.85f, 0.92f, 1f, 0.28f));

        public static Texture2D GlassPill => glassPillTex ??= CreateRoundedGlassTex(96, 48, 14,
            new Color(0.11f, 0.16f, 0.24f, 0.86f),
            new Color(0.16f, 0.22f, 0.32f, 0.90f),
            new Color(0.75f, 0.86f, 1f, 0.22f));

        public static Texture2D ActivePill => activePillTex ??= CreateRoundedGlassTex(96, 48, 14,
            new Color(0.14f, 0.32f, 0.56f, 0.95f),
            new Color(0.22f, 0.46f, 0.76f, 0.98f),
            new Color(0.65f, 0.88f, 1f, 0.65f));

        public static Texture2D GoldButton => goldButtonTex ??= CreateRoundedGlassTex(128, 56, 16,
            new Color(0.92f, 0.64f, 0.14f, 0.98f),
            new Color(1.00f, 0.82f, 0.32f, 1.00f),
            new Color(1.00f, 0.96f, 0.78f, 0.78f));

        public static void DrawGlassPanel(Rect rect)
        {
            var prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(rect, GlassCard, ScaleMode.StretchToFill);
            GUI.color = prev;
        }

        public static bool DrawGlassButton(Rect rect, string label, int fontSize, bool primary = false, bool active = false)
        {
            bool pressed = GUIUtility.hotControl != 0 && rect.Contains(Event.current.mousePosition);
            var prev = GUI.color;
            GUI.color = pressed ? new Color(0.84f, 0.84f, 0.84f, 1f) : Color.white;
            Texture2D tex = primary ? GoldButton : (active ? ActivePill : GlassPill);
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill);
            GUI.color = prev;

            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(4, 4, 2, 2),
                normal = { textColor = primary ? new Color(0.06f, 0.08f, 0.12f, 1f) : Color.white }
            };
            GUI.Label(rect, label, style);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public static Texture2D GetVenueThumbnail(VenuePresetKind venue)
        {
            if (VenueThumbCache.TryGetValue(venue, out var tex) && tex != null) return tex;
            (Color top, Color bot, Color accent) = venue switch
            {
                VenuePresetKind.Indoor => (new Color(0.10f, 0.12f, 0.24f), new Color(0.82f, 0.56f, 0.16f), new Color(0.95f, 0.78f, 0.22f)),
                VenuePresetKind.Theater90s => (new Color(0.08f, 0.12f, 0.19f), new Color(0.68f, 0.42f, 0.22f), new Color(0.84f, 0.20f, 0.24f)),
                VenuePresetKind.MedCliff => (new Color(0.24f, 0.58f, 0.88f), new Color(0.76f, 0.56f, 0.36f), new Color(0.98f, 0.84f, 0.46f)),
                VenuePresetKind.TokyoRooftop => (new Color(0.06f, 0.08f, 0.18f), new Color(0.18f, 0.26f, 0.44f), new Color(0.94f, 0.24f, 0.28f)),
                VenuePresetKind.ShonanCoast => (new Color(0.32f, 0.68f, 0.92f), new Color(0.18f, 0.44f, 0.58f), new Color(0.96f, 0.78f, 0.32f)),
                VenuePresetKind.BeachSunset => (new Color(0.86f, 0.34f, 0.42f), new Color(0.94f, 0.64f, 0.28f), new Color(0.98f, 0.86f, 0.54f)),
                VenuePresetKind.LunarCrater => (new Color(0.04f, 0.05f, 0.09f), new Color(0.34f, 0.36f, 0.40f), new Color(0.38f, 0.72f, 0.96f)),
                VenuePresetKind.RainyCourt => (new Color(0.14f, 0.22f, 0.28f), new Color(0.18f, 0.32f, 0.36f), new Color(0.82f, 0.24f, 0.22f)),
                VenuePresetKind.ArcticSnow => (new Color(0.06f, 0.26f, 0.28f), new Color(0.66f, 0.80f, 0.88f), new Color(0.36f, 0.94f, 0.68f)),
                VenuePresetKind.SpanishQuarter => (new Color(0.28f, 0.56f, 0.84f), new Color(0.72f, 0.34f, 0.22f), new Color(0.94f, 0.74f, 0.30f)),
                VenuePresetKind.ViceStreet => (new Color(0.24f, 0.12f, 0.38f), new Color(0.18f, 0.20f, 0.24f), new Color(0.96f, 0.28f, 0.68f)),
                VenuePresetKind.FlowerCourt => (new Color(0.34f, 0.66f, 0.90f), new Color(0.24f, 0.56f, 0.24f), new Color(0.98f, 0.78f, 0.86f)),
                VenuePresetKind.WalkingCastle => (new Color(0.30f, 0.60f, 0.88f), new Color(0.56f, 0.40f, 0.24f), new Color(0.92f, 0.88f, 0.80f)),
                VenuePresetKind.Rainforest => (new Color(0.36f, 0.42f, 0.24f), new Color(0.18f, 0.32f, 0.18f), new Color(0.96f, 0.82f, 0.42f)),
                VenuePresetKind.ChristmasEve => (new Color(0.08f, 0.14f, 0.24f), new Color(0.14f, 0.32f, 0.20f), new Color(0.98f, 0.80f, 0.28f)),
                _ => (new Color(0.12f, 0.16f, 0.24f), new Color(0.34f, 0.40f, 0.50f), Color.white)
            };
            tex = CreateVenueThumbTex(96, 54, top, bot, accent);
            VenueThumbCache[venue] = tex;
            return tex;
        }

        private static Texture2D CreateVenueThumbTex(int w, int h, Color top, Color bot, Color accent)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            float r = 10f;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color grad = Color.Lerp(bot, top, v);
                for (int x = 0; x < w; x++)
                {
                    float alpha = RoundedMask(x, y, w, h, r);
                    Color c = grad;
                    // Subtle court horizon stripe & glowing accent bar
                    if (y >= 12 && y <= 14) c = Color.Lerp(c, accent, 0.85f);
                    if (y >= h - 3 && alpha > 0.5f) c = Color.Lerp(c, Color.white, 0.25f);
                    c.a = alpha;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        private static Texture2D CreateRoundedGlassTex(int w, int h, float radius, Color bot, Color top, Color border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color fill = Color.Lerp(bot, top, v);
                for (int x = 0; x < w; x++)
                {
                    float outer = RoundedMask(x, y, w, h, radius);
                    float inner = RoundedMask(x, y, w, h, Mathf.Max(1f, radius - 1.5f), 1.6f);
                    float edge = Mathf.Clamp01(outer - inner);
                    Color c = Color.Lerp(fill, border, edge * border.a);
                    c.a = fill.a * outer + edge * border.a * (1f - fill.a);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        private static float RoundedMask(int x, int y, int w, int h, float r, float inset = 0f)
        {
            float px = Mathf.Min(x - inset, (w - 1 - inset) - x);
            float py = Mathf.Min(y - inset, (h - 1 - inset) - y);
            if (px < 0f || py < 0f) return 0f;
            if (px >= r || py >= r) return 1f;
            float dx = r - px;
            float dy = r - py;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(r - dist + 0.5f);
        }
    }
}
