using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Web 1:1 replay cinema overlay: animated top/bottom letterbox (#lbT/#lbB),
    /// blinking ● REPLAY 精彩回放 tag (#repTag), camera badge (#repCam) and
    /// skip button (#repSkip).
    /// </summary>
    public sealed class AiBAReplayCinemaHud : MonoBehaviour
    {
        public const string DefaultCameraLabel = "机位 1 · 侧翼跟踪";

        private const float BarSeconds = 0.4f;
        private const float BarHeightFactor = 0.11f;

        private static readonly Color BarColor = Color.black;
        private static readonly Color TagColor = new Color(1f, 0.251f, 0.251f);
        private static readonly Color CamColor = new Color(0.867f, 0.867f, 0.867f);
        private static readonly Color ButtonTop = new Color(0.49f, 0.49f, 0.56f);
        private static readonly Color ButtonMid = new Color(0.35f, 0.35f, 0.42f);
        private static readonly Color ButtonBottom = new Color(0.27f, 0.27f, 0.35f);
        private static readonly Color Ink = new Color(0.07f, 0.07f, 0.07f);

        private bool active;
        private bool skipped;
        private string cameraLabel = DefaultCameraLabel;
        private float shownAt = -1f;
        private float hiddenAt = -1f;

        public bool IsActive => active;

        public static AiBAReplayCinemaHud Ensure(GameObject host)
        {
            var hud = host.GetComponent<AiBAReplayCinemaHud>();
            if (hud == null) hud = host.AddComponent<AiBAReplayCinemaHud>();
            return hud;
        }

        public void Begin(string label = null)
        {
            if (!string.IsNullOrEmpty(label)) cameraLabel = label;
            active = true;
            skipped = false;
            shownAt = Time.unscaledTime;
            hiddenAt = -1f;
        }

        public void End() => SetShowing(false);

        public void SetShowing(bool on, string label = null)
        {
            if (!string.IsNullOrEmpty(label)) cameraLabel = label;
            if (on)
            {
                if (!active || skipped) Begin(label);
                return;
            }
            if (!active) return;
            active = false;
            if (hiddenAt < 0f) hiddenAt = Time.unscaledTime;
        }

        public void Skip()
        {
            if (!active || skipped) return;
            skipped = true;
            if (hiddenAt < 0f) hiddenAt = Time.unscaledTime;
        }

        /// <summary>Draws the overlay; returns true while it covers the game UI.</summary>
        public bool Draw(Rect safe, float scale, System.Action onSkip = null)
        {
            float now = Time.unscaledTime;
            float progress;
            if (active && !skipped && shownAt >= 0f)
                progress = Mathf.Clamp01((now - shownAt) / BarSeconds);
            else if (hiddenAt >= 0f)
                progress = 1f - Mathf.Clamp01((now - hiddenAt) / BarSeconds);
            else
                progress = 0f;
            if (progress <= 0.0005f) return false;

            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float barH = safe.height * BarHeightFactor * eased;
            Fill(new Rect(safe.x, safe.y, safe.width, barH), BarColor);
            Fill(new Rect(safe.x, safe.yMax - barH, safe.width, barH), BarColor);

            if (!active || skipped) return true;

            float inset = 18f * scale;
            float edge = Mathf.Max(safe.height * 0.12f, 70f * scale);

            bool blinkOn = Mathf.Repeat(now, 1f) < 0.5f;
            var tagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = blinkOn ? TagColor : new Color(TagColor.r, TagColor.g, TagColor.b, 0.25f) }
            };
            float tagY = safe.y + edge;
            var tagRect = new Rect(inset, tagY, safe.width * 0.5f, 24f * scale);
            LabelShadow(tagRect, "● REPLAY 精彩回放", tagStyle, 2f * scale, blinkOn ? 0.85f : 0.22f);
            GUI.Label(tagRect, "● REPLAY 精彩回放", tagStyle);

            var camStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = CamColor }
            };
            var camRect = new Rect(safe.xMax - inset - safe.width * 0.62f, tagY, safe.width * 0.62f, 24f * scale);
            LabelShadow(camRect, cameraLabel, camStyle, 2f * scale, 0.85f);
            GUI.Label(camRect, cameraLabel, camStyle);
            float labelWidth = camStyle.CalcSize(new GUIContent(cameraLabel)).x;
            DrawVideoIcon(new Rect(camRect.xMax - labelWidth - 24f * scale, tagY + 4f * scale, 17f * scale, 16f * scale));

            float btnW = 104f * scale;
            float btnH = 40f * scale;
            var btnRect = new Rect(
                safe.xMax - inset - btnW,
                safe.yMax - edge - btnH,
                btnW,
                btnH);
            if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
            {
                Skip();
                onSkip?.Invoke();
            }

            float shade = 4f * scale;
            Fill(new Rect(btnRect.x, btnRect.y + shade, btnRect.width, btnRect.height), BarColor);
            Fill(btnRect, Ink);
            var inner = new Rect(btnRect.x + 3f * scale, btnRect.y + 3f * scale, btnRect.width - 6f * scale, btnRect.height - 6f * scale);
            Fill(inner, ButtonBottom);
            Fill(new Rect(inner.x, inner.y, inner.width, inner.height * 0.55f), ButtonMid);
            Fill(new Rect(inner.x, inner.y, inner.width, inner.height * 0.28f), ButtonTop);
            Fill(new Rect(inner.x, inner.y, inner.width, Mathf.Max(1f, 2f * scale)), new Color(1f, 1f, 1f, 0.35f));

            var skipStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            LabelShadow(inner, "跳过 ≫", skipStyle, 2f * scale, 0.9f);
            GUI.Label(inner, "跳过 ≫", skipStyle);
            return true;
        }

        private static void DrawVideoIcon(Rect rect)
        {
            float line = Mathf.Max(1f, rect.height * 0.12f);
            Fill(new Rect(rect.x, rect.y, rect.width, line), CamColor);
            Fill(new Rect(rect.x, rect.yMax - line, rect.width, line), CamColor);
            Fill(new Rect(rect.x, rect.y, line, rect.height), CamColor);
            Fill(new Rect(rect.xMax - line, rect.y, line, rect.height), CamColor);
            float lensX = rect.xMax + line;
            Fill(new Rect(lensX, rect.y + rect.height * 0.3f, rect.width * 0.16f, rect.height * 0.4f), CamColor);
            Fill(new Rect(lensX + rect.width * 0.16f, rect.y + rect.height * 0.15f, rect.width * 0.12f, rect.height * 0.7f), CamColor);
        }

        private static void LabelShadow(Rect rect, string text, GUIStyle style, float offset, float alpha)
        {
            var shadowStyle = new GUIStyle(style);
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, alpha);
            GUI.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), text, shadowStyle);
        }

        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
