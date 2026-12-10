using System;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-19 pause panel, 1:1 port of src/ui/pause.js (repaired per Codex IOS-PARITY-AUDIT-2026-12-07):
    /// - QD-19-a: Interactive in-pause Settings sub-panel (returnToPause: true, keeps clock & score frozen)
    /// - QD-19-b: Compact Web mobile proportions (~292pt -> ~539px at 720x1280 vs Web 538px) + 4 action glyphs.
    /// </summary>
    public sealed class AiBAPausePanelController : MonoBehaviour
    {
        public readonly struct View
        {
            public readonly string ModeLabel;
            public readonly string Progress;
            public readonly string CameraLabel;
            public readonly bool Muted;
            public readonly Action Resume;
            public readonly Action Restart;
            public readonly Action Quit;
            public readonly Action CycleCamera;
            public readonly Action ToggleMute;
            public readonly Action OpenSettings;
            /// <summary>
            /// 进入自定义视角调镜（Web 设置面板「自定义视角」区块的「调整」按钮）；
            /// 参数为槽位序号 0/1。为空时设置面板不显示调镜行。
            /// </summary>
            public readonly Action<int> EditCustomCamera;

            public View(string modeLabel, string progress, string cameraLabel, bool muted,
                Action resume, Action restart, Action quit, Action cycleCamera, Action toggleMute, Action openSettings,
                Action<int> editCustomCamera = null)
            {
                ModeLabel = modeLabel;
                Progress = progress;
                CameraLabel = cameraLabel;
                Muted = muted;
                Resume = resume;
                Restart = restart;
                Quit = quit;
                CycleCamera = cycleCamera;
                ToggleMute = toggleMute;
                OpenSettings = openSettings;
                EditCustomCamera = editCustomCamera;
            }
        }

        private static readonly Color Ink = new Color(0.106f, 0.106f, 0.141f, 1f);          // #1b1b24
        private static readonly Color InkRing = new Color(0.290f, 0.290f, 0.369f, 1f);      // #4a4a5e
        private static readonly Color CardFill = new Color(0.137f, 0.137f, 0.180f, 1f);     // #23232e
        // 暂停面板暗玻璃底板：透出背后球场，避免不透明死黑块
        private static readonly Color GlassPanel = new Color(0.082f, 0.086f, 0.118f, 0.82f);
        // 全屏遮罩：压暗但不吞掉画面层次
        private static readonly Color GlassScrim = new Color(0.016f, 0.024f, 0.047f, 0.62f);
        // 玻璃顶部边缘高光
        private static readonly Color GlassEdge = new Color(0.62f, 0.70f, 0.82f, 0.35f);
        private static readonly Color Gold = new Color(1f, 0.824f, 0.247f, 1f);             // #ffd23f
        private static readonly Color Meta = new Color(0.557f, 0.639f, 0.722f, 1f);         // #8ea3b8
        private static readonly Color Soft = new Color(0.604f, 0.671f, 0.729f, 1f);         // #9ab
        private static readonly Color GreenTop = new Color(0.475f, 0.878f, 0.416f, 1f);
        private static readonly Color GreenMid = new Color(0.247f, 0.639f, 0.216f, 1f);
        private static readonly Color GreenBot = new Color(0.173f, 0.478f, 0.149f, 1f);
        private static readonly Color GoldTop = new Color(1f, 0.824f, 0.247f, 1f);
        private static readonly Color GoldMid = new Color(0.910f, 0.647f, 0.118f, 1f);
        private static readonly Color GoldBot = new Color(0.725f, 0.478f, 0.063f, 1f);
        private static readonly Color RedTop = new Color(1f, 0.482f, 0.420f, 1f);
        private static readonly Color RedMid = new Color(0.839f, 0.231f, 0.180f, 1f);
        private static readonly Color RedBot = new Color(0.612f, 0.141f, 0.098f, 1f);
        private static readonly Color GrayTop = new Color(0.490f, 0.490f, 0.561f, 1f);
        private static readonly Color GrayMid = new Color(0.353f, 0.353f, 0.424f, 1f);
        private static readonly Color GrayBot = new Color(0.275f, 0.275f, 0.353f, 1f);

        private static bool Zh => AiBALocalization.Current == AiBALanguage.ZhCN;
        private static string L(string zh, string en) => Zh ? zh : en;

        public bool IsSettingsOpen { get; private set; }
        public void OpenSettingsSubpanel() => IsSettingsOpen = true;
        public void CloseSettingsSubpanel() => IsSettingsOpen = false;

        public static AiBAPausePanelController Ensure(GameObject host) =>
            host.GetComponent<AiBAPausePanelController>() ?? host.AddComponent<AiBAPausePanelController>();

        public void Draw(Rect safe, float scale, View view)
        {
            Fill(safe, GlassScrim);
            if (IsSettingsOpen)
            {
                DrawPausedSettings(safe, scale, view);
                return;
            }

            // Exact Web styles.css mobile proportions at 720x1280: ~298pt x ~291pt -> ~550px x ~537px (Web: 552px x 538px)
            float boxW = Mathf.Min(safe.width - 28f * scale, 298f * scale);
            float padX = 14f * scale;
            float padY = 10f * scale;
            float contentW = boxW - padX * 2f;
            float metaH = 12f * scale;
            float titleH = 22f * scale;
            float cardH = 42f * scale;
            float quickH = 26f * scale;
            float actionH = 31f * scale;
            float actionGap = 5f * scale;
            float boxH = padY * 2f + metaH + 3f * scale + titleH + 5f * scale + cardH +
                6f * scale + quickH + 6f * scale + actionH * 4f + actionGap * 3f;
            var box = new Rect(safe.center.x - boxW * 0.5f, safe.center.y - boxH * 0.5f, boxW, boxH);

            Fill(new Rect(box.x + 4f * scale, box.y + 8f * scale, box.width, box.height), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(box.x - 2.5f * scale, box.y - 2.5f * scale, box.width + 5f * scale, box.height + 5f * scale), InkRing);
            Fill(new Rect(box.x - 3.5f * scale, box.y - 3.5f * scale, box.width + 7f * scale, box.height + 7f * scale), Color.black);
            Fill(box, GlassPanel);
            // 顶部 1px 玻璃反光边，强调"暗玻璃"而不是纯色块
            Fill(new Rect(box.x, box.y, box.width, Mathf.Max(1f, 1.2f * scale)), GlassEdge);

            float x = box.x + padX;
            float y = box.y + padY;

            Label(new Rect(x, y, contentW, metaH), L("游戏已暂停", "GAME PAUSED"),
                Mathf.Max(9, Mathf.RoundToInt(9.5f * scale)), Meta, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            y += metaH + 4f * scale;

            Label(new Rect(x, y, contentW, titleH), view.ModeLabel ?? "",
                Mathf.Max(14, Mathf.RoundToInt(20f * scale)), Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            y += titleH + 6f * scale;

            var card = new Rect(x, y, contentW, cardH);
            Fill(new Rect(card.x - 1.5f * scale, card.y - 1.5f * scale, card.width + 3f * scale, card.height + 3f * scale), new Color(0.267f, 0.267f, 0.353f, 1f));
            Fill(new Rect(card.x - 2.5f * scale, card.y - 2.5f * scale, card.width + 5f * scale, card.height + 5f * scale), Color.black);
            Fill(card, CardFill);
            var lineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(10, Mathf.RoundToInt(11.5f * scale)),
                richText = true,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            Font cjk = WebParityHudRenderer.GetCjkFont();
            if (cjk != null) lineStyle.font = cjk;
            lineStyle.normal.textColor = new Color(0.933f, 0.969f, 1f, 1f);
            GUI.Label(new Rect(card.x + 8f * scale, card.y + 5f * scale, card.width - 16f * scale, card.height * 0.5f),
                string.Format(L("当前进度：<b><color=#FFD23F>{0}</color></b>", "PROGRESS: <b><color=#FFD23F>{0}</color></b>"),
                    view.Progress ?? ""), lineStyle);
            var noteStyle = new GUIStyle(lineStyle) { richText = false };
            noteStyle.normal.textColor = Soft;
            noteStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(10f * scale));
            GUI.Label(new Rect(card.x + 8f * scale, card.y + card.height * 0.52f, card.width - 16f * scale, card.height * 0.44f),
                L("可以继续、重开当前模式，或直接返回首页。", "Resume, restart this mode, or return home."), noteStyle);
            y += cardH + 8f * scale;

            float gap = 6f * scale;
            float quickW = (contentW - gap) * 0.5f;
            if (ChunkyButton(new Rect(x, y, quickW, quickH), L("视角 · ", "CAM · ") + (view.CameraLabel ?? ""),
                    scale, GrayTop, GrayMid, GrayBot, Mathf.Max(9, Mathf.RoundToInt(10f * scale))))
                view.CycleCamera?.Invoke();
            if (ChunkyButton(new Rect(x + quickW + gap, y, quickW, quickH),
                    L("声音 · ", "SOUND · ") + (view.Muted ? L("开启声音", "UNMUTE") : L("静音", "MUTE")),
                    scale, GrayTop, GrayMid, GrayBot, Mathf.Max(9, Mathf.RoundToInt(10f * scale))))
                view.ToggleMute?.Invoke();
            y += quickH + 8f * scale;

            int actFont = Mathf.Max(11, Mathf.RoundToInt(12.5f * scale));
            if (ChunkyButton(new Rect(x, y, contentW, actionH), L("继续比赛", "RESUME"), scale,
                    GreenTop, GreenMid, GreenBot, actFont, AiBAVectorGlyphs.Glyph.Play))
            {
                IsSettingsOpen = false;
                view.Resume?.Invoke();
            }
            y += actionH + actionGap;

            if (ChunkyButton(new Rect(x, y, contentW, actionH), L("游戏设置", "GAME SETTINGS"), scale,
                    GrayTop, GrayMid, GrayBot, actFont, AiBAVectorGlyphs.Glyph.Gear))
            {
                if (view.OpenSettings != null) view.OpenSettings.Invoke();
                else OpenSettingsSubpanel();
            }
            y += actionH + actionGap;

            if (ChunkyButton(new Rect(x, y, contentW, actionH), L("重开当前模式", "RESTART MODE"), scale,
                    GoldTop, GoldMid, GoldBot, actFont, AiBAVectorGlyphs.Glyph.Restart))
            {
                IsSettingsOpen = false;
                view.Restart?.Invoke();
            }
            y += actionH + actionGap;

            if (ChunkyButton(new Rect(x, y, contentW, actionH), L("返回首页", "RETURN HOME"), scale,
                    RedTop, RedMid, RedBot, actFont, AiBAVectorGlyphs.Glyph.Home))
            {
                IsSettingsOpen = false;
                view.Quit?.Invoke();
            }
        }

        private void DrawPausedSettings(Rect safe, float scale, View view)
        {
            // 1:1 Web openPausedSettings -> src/perf-settings.js (returnToPause: true): stays paused, returns to Pause panel
            float boxW = Mathf.Min(safe.width - 28f * scale, 298f * scale);
            float padX = 14f * scale;
            float padY = 12f * scale;
            float contentW = boxW - padX * 2f;
            float actionH = 30f * scale;
            float gap = 5f * scale;
            // 行数 = 视角机位 / 自定义视角调镜 / 声音 / 帧率 / 分辨率 / 语言 / 恢复默认 + 余量
            float boxH = padY * 2f + 12f * scale + 24f * scale + (actionH + gap) * 8f + 26f * scale;
            var box = new Rect(safe.center.x - boxW * 0.5f, safe.center.y - boxH * 0.5f, boxW, boxH);

            Fill(new Rect(box.x + 4f * scale, box.y + 8f * scale, box.width, box.height), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(box.x - 2.5f * scale, box.y - 2.5f * scale, box.width + 5f * scale, box.height + 5f * scale), InkRing);
            Fill(new Rect(box.x - 3.5f * scale, box.y - 3.5f * scale, box.width + 7f * scale, box.height + 7f * scale), Color.black);
            Fill(box, GlassPanel);
            // 顶部 1px 玻璃反光边，强调"暗玻璃"而不是纯色块
            Fill(new Rect(box.x, box.y, box.width, Mathf.Max(1f, 1.2f * scale)), GlassEdge);

            float x = box.x + padX;
            float y = box.y + padY;
            Label(new Rect(x, y, contentW, 12f * scale), L("暂停中 · 比赛时钟已冻结", "PAUSED · CLOCK FROZEN"),
                Mathf.Max(9, Mathf.RoundToInt(9f * scale)), Meta, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            y += 14f * scale;
            Label(new Rect(x, y, contentW, 22f * scale), L("游戏设置", "GAME SETTINGS"),
                Mathf.Max(14, Mathf.RoundToInt(17f * scale)), Gold, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            y += 26f * scale;

            int btnFont = Mathf.Max(10, Mathf.RoundToInt(11f * scale));
            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("视角机位：", "CAMERA: ") + (view.CameraLabel ?? ""), scale, GrayTop, GrayMid, GrayBot, btnFont))
                view.CycleCamera?.Invoke();
            y += actionH + gap;

            // Web 设置面板「自定义视角」区块（src/rendering/camera.js customCameraSettingsMarkup 的 AIBACameraBeginEdit 按钮）。
            if (view.EditCustomCamera != null)
            {
                float halfW = (contentW - gap) * 0.5f;
                if (ChunkyButton(new Rect(x, y, halfW, actionH),
                        L("调镜 1（拖动/缩放）", "EDIT CAM 1"), scale, GoldTop, GoldMid, GoldBot, btnFont))
                    view.EditCustomCamera(0);
                if (ChunkyButton(new Rect(x + halfW + gap, y, halfW, actionH),
                        L("调镜 2（拖动/缩放）", "EDIT CAM 2"), scale, GoldTop, GoldMid, GoldBot, btnFont))
                    view.EditCustomCamera(1);
                y += actionH + gap;
            }

            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("游戏声音：", "AUDIO: ") + (view.Muted ? L("已静音", "MUTED") : L("开启中", "ON")),
                    scale, GrayTop, GrayMid, GrayBot, btnFont))
                view.ToggleMute?.Invoke();
            y += actionH + gap;

            int fpsTarget = PlayerPrefs.GetInt("aiba_pref_fps", 60);
            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L($"帧率上限：{fpsTarget} FPS（点此切换）", $"FPS CAP: {fpsTarget} FPS"), scale, GrayTop, GrayMid, GrayBot, btnFont))
            {
                int nextFps = fpsTarget >= 120 ? 60 : 120;
                PlayerPrefs.SetInt("aiba_pref_fps", nextFps);
                Application.targetFrameRate = nextFps;
            }
            y += actionH + gap;

            int ecoRes = PlayerPrefs.GetInt("aiba_pref_eco_res", 0);
            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("渲染分辨率：", "RENDER SCALE: ") + (ecoRes == 1 ? L("省电 75%", "ECO 75%") : L("高清 100%", "NATIVE 100%")),
                    scale, GrayTop, GrayMid, GrayBot, btnFont))
            {
                int nextEco = ecoRes == 1 ? 0 : 1;
                PlayerPrefs.SetInt("aiba_pref_eco_res", nextEco);
                QualitySettings.resolutionScalingFixedDPIFactor = nextEco == 1 ? 0.75f : 1.0f;
            }
            y += actionH + gap;

            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("界面语言：中文（切英文）", "LANGUAGE: EN (TO ZH)"), scale, GrayTop, GrayMid, GrayBot, btnFont))
                AiBALocalization.ToggleLanguage();
            y += actionH + gap;

            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("恢复默认设置", "RESET DEFAULTS"), scale, GoldTop, GoldMid, GoldBot, btnFont))
            {
                PlayerPrefs.SetInt("aiba_pref_fps", 60);
                PlayerPrefs.SetInt("aiba_pref_eco_res", 0);
                Application.targetFrameRate = 60;
                QualitySettings.resolutionScalingFixedDPIFactor = 1.0f;
            }
            y += actionH + gap + 3f * scale;

            if (ChunkyButton(new Rect(x, y, contentW, actionH),
                    L("← 返回暂停菜单", "← BACK TO PAUSE"), scale, GreenTop, GreenMid, GreenBot, btnFont))
                CloseSettingsSubpanel();
            y += actionH + 8f * scale;

            Label(new Rect(x, y, contentW, 14f * scale),
                L($"版本号：{AiBABuildVersion.FullVersion}", $"VERSION: {AiBABuildVersion.FullVersion}"),
                Mathf.Max(9, Mathf.RoundToInt(9.5f * scale)), Meta, FontStyle.Bold, TextAnchor.MiddleCenter, false);
        }

        private static bool ChunkyButton(Rect rect, string label, float scale,
            Color top, Color mid, Color bot, int fontSize,
            AiBAVectorGlyphs.Glyph glyph = AiBAVectorGlyphs.Glyph.None)
        {
            bool pressed = GUIUtility.hotControl != 0 && rect.Contains(Event.current.mousePosition);
            float sink = pressed ? 2.5f * scale : 0f;
            var body = new Rect(rect.x, rect.y + sink, rect.width, rect.height);

            Fill(new Rect(rect.x, rect.y + 3f * scale, rect.width, rect.height), Color.black);
            Fill(new Rect(body.x - 2f * scale, body.y - 2f * scale, body.width + 4f * scale, body.height + 4f * scale), Color.black);
            Fill(body, mid);
            Fill(new Rect(body.x, body.y, body.width, body.height * 0.45f), top);
            Fill(new Rect(body.x, body.y + body.height * 0.72f, body.width, body.height * 0.28f), bot);
            Fill(new Rect(body.x + 2f * scale, body.y + 2f * scale, body.width - 4f * scale, Mathf.Max(1f, 1.5f * scale)),
                new Color(1f, 1f, 1f, 0.35f));

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(4, 4, 2, 2)
            };
            Font cjk = WebParityHudRenderer.GetCjkFont();
            if (cjk != null) style.font = cjk;
            style.normal.textColor = Color.white;
            var shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(body.x + 1.5f * scale, body.y + 2f * scale, body.width, body.height), label, shadow);
            GUI.Label(body, label, style);
            // 图标一律矢量自绘，杜绝 TTF 缺字形导致的空心方框 □
            if (glyph != AiBAVectorGlyphs.Glyph.None)
            {
                float iconSize = Mathf.Min(body.height * 0.62f, 20f * scale);
                var iconRect = new Rect(body.x + 9f * scale, body.y + (body.height - iconSize) * 0.5f, iconSize, iconSize);
                AiBAVectorGlyphs.Draw(iconRect, glyph, new Color(1f, 1f, 1f, 0.92f));
            }
            return GUI.Button(body, GUIContent.none, GUIStyle.none);
        }

        private static void Label(Rect rect, string text, int fontSize, Color color, FontStyle style,
            TextAnchor anchor, bool shadow)
        {
            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = style,
                alignment = anchor,
                clipping = TextClipping.Clip
            };
            Font cjk = WebParityHudRenderer.GetCjkFont();
            if (cjk != null) labelStyle.font = cjk;
            labelStyle.normal.textColor = color;
            if (shadow)
            {
                var back = new GUIStyle(labelStyle);
                back.normal.textColor = Color.black;
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, back);
            }
            GUI.Label(rect, text, labelStyle);
        }

        private static void Fill(Rect rect, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
