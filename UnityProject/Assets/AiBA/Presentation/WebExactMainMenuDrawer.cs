using System;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen Web index.html + src/ui/menu.js + styles.css (.coverHero,
    /// .playerProfile, .modeTile.rush.featured, .modePlay parallelogram, .quickModes 2+1 chamfered
    /// polygon tiles, .panoModeBar, .leaderboardDock) using anti-aliased procedural polygon textures.
    /// Zero rounded-bubble IMGUI slop; exact colors, typography hierarchy, and spacing.
    /// </summary>
    public static class WebExactMainMenuDrawer
    {
        private const string NicknamePrefKey = "aiba_player_nickname_v1";
        // UI-FINISH · 昵称收起状态落盘：0 = 展开，1 = 收起；默认收起，杀进程重启后仍保持收起。
        private const string NicknameCollapsedKey = "aiba.nickname.collapsed";

        private static Texture2D scrimTex;
        private static Texture2D topVideoFadeTex;
        private static Texture2D videoDimTex;
        private static Texture2D featuredCardTex;
        private static Texture2D goldSlantBtnTex;
        private static Texture2D quickPrimaryTex;
        private static Texture2D quickDefaultTex;
        private static Texture2D circleInfoGoldTex;
        private static Texture2D circleInfoSlateTex;
        private static Texture2D profileBarTex;
        private static Texture2D panoBarTex;
        private static Texture2D leaderboardBtnTex;
        private static Texture2D gearBtnTex;
        private static Texture2D brandLogoTex;
        // Wave2: profile bar folds away smoothly once the player confirms the nickname and takes the court.
        private static float profileCollapseStart = -1f;
        private static bool brandLogoLoaded;
        private static string playerNickname;
        private static bool settingsDrawerOpen;
        // UI-FINISH · 收起态持久化（默认收起）+ 只读一次的初始化标记。
        private static bool nicknameCollapsed = true;
        private static bool nicknameStateLoaded;

        public static void Draw(
            Rect safe,
            float scale,
            Texture2D staticCoverTex,
            Texture videoTex,
            float videoFadeAlpha,
            Action<GameModeKind> onEnterMode,
            Action<string> onOpenModeInfo,
            Action onOpenLeaderboard,
            Action onToggleSound,
            bool isMuted,
            Action onToggleLanguage,
            Action onOpenVenues,
            Action onOpenLocker)
        {
            EnsureAssets();
            if (playerNickname == null)
                playerNickname = PlayerPrefs.GetString(NicknamePrefKey, "TigerBro");
            if (!nicknameStateLoaded)
            {
                nicknameCollapsed = PlayerPrefs.GetInt(NicknameCollapsedKey, 1) == 1;
                nicknameStateLoaded = true;
            }

            // 1. Wave2 Web parity: 100% full-bleed hero (object-fit:cover / aspectFill) instead of a
            //    top-cropped video band over an opaque black floor. Cards below stay translucent so the
            //    stadium footage keeps reading through them, matching the Web full-bleed cover.
            Color prev = GUI.color;
            Rect fullScreen = new Rect(0f, 0f, Screen.width, Screen.height);
            WebParityHudRenderer.FillRect(fullScreen, new Color(3f / 255f, 5f / 255f, 9f / 255f, 1f));

            Rect topVideoRect = fullScreen;

            if (staticCoverTex != null)
            {
                GUI.color = Color.white;
                DrawCoverCropped(topVideoRect, staticCoverTex, 0.5f, 0.42f);
            }
            float clampedFade = Mathf.Clamp01(videoFadeAlpha);
            if (videoTex != null && clampedFade > 0.005f)
            {
                GUI.color = new Color(1f, 1f, 1f, clampedFade);
                DrawCoverCropped(topVideoRect, videoTex, 0.5f, 0.42f);
            }
            GUI.color = Color.white;
            GUI.DrawTexture(topVideoRect, topVideoFadeTex != null ? topVideoFadeTex : scrimTex, ScaleMode.StretchToFill);
            // UI-FINISH · 首页视频压暗：UI 层叠一层柔和藏青暗角（中心 14% → 四角 40%），让卡片与文案对比度
            // 对齐 Web 原版观感。只走 UI 贴图 + 颜色叠加，不动 shader / 材质 / 渲染管线，画面不会压到发黑。
            if (videoDimTex != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(topVideoRect, videoDimTex, ScaleMode.StretchToFill);
            }

            float pad = 18f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;

            // 2. Top-left single square Settings gear icon (exact web_01_main_menu.jpg, vector-baked SDF gear)
            Rect gearRect = new Rect(x, safe.y + 10f * scale, 34f * scale, 34f * scale);
            GUI.DrawTexture(gearRect, gearBtnTex, ScaleMode.StretchToFill);
            if (GUI.Button(gearRect, GUIContent.none, GUIStyle.none))
                settingsDrawerOpen = !settingsDrawerOpen;

            if (settingsDrawerOpen)
            {
                float sx = gearRect.xMax + 8f * scale;
                float sw = 66f * scale;
                if (DrawCompactSteelBtn(new Rect(sx, gearRect.y, sw, 34f * scale), isMuted ? "静音" : "声音", scale))
                    onToggleSound?.Invoke();
                sx += sw + 6f * scale;
                if (DrawCompactSteelBtn(new Rect(sx, gearRect.y, sw, 34f * scale), "中/EN", scale))
                    onToggleLanguage?.Invoke();
                sx += sw + 6f * scale;
                if (DrawCompactSteelBtn(new Rect(sx, gearRect.y, sw, 34f * scale), "球馆", scale))
                {
                    settingsDrawerOpen = false;
                    onOpenVenues?.Invoke();
                }
                sx += sw + 6f * scale;
                if (DrawCompactSteelBtn(new Rect(sx, gearRect.y, sw, 34f * scale), "球员", scale))
                {
                    settingsDrawerOpen = false;
                    onOpenLocker?.Invoke();
                }

                Rect verRect = new Rect(gearRect.x, gearRect.yMax + 6f * scale, 168f * scale, 20f * scale);
                GUI.color = new Color(0.05f, 0.08f, 0.12f, 0.82f);
                GUI.DrawTexture(verRect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(verRect.x + 8f * scale, verRect.y, verRect.width - 16f * scale, verRect.height),
                    $"版本 {AiBABuildVersion.FullVersion}",
                    MakeStyle(9.5f * scale, new Color(0.78f, 0.85f, 0.92f), FontStyle.Bold, TextAnchor.MiddleLeft));
            }

            // 3. Bottom-anchored stack over the full-bleed hero (Web index.html bottom stack).
            float logoW = Mathf.Min(w * 0.58f, 204f * scale);
            float logoH = brandLogoTex != null ? logoW * (425f / 768f) : 44f * scale;
            float profHRest = 54f * scale;
            float profChipH = 30f * scale;
            float profileCollapse = 0f;
            if (nicknameCollapsed)
                profileCollapse = profileCollapseStart >= 0f
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - profileCollapseStart) / 0.42f))
                    : 1f;
            float profH = profHRest * (1f - profileCollapse);
            // 收起后不留空白占位：折叠态改画一枚可点击的小 chip，占位高度随之收缩。
            float profBlockH = profH > 1f ? profH : profChipH;
            float profBlockGap = profH > 1f ? 10f * scale : 6f * scale;
            float rushH = 100f * scale;
            float qH = 72f * scale;
            float panoH = 60f * scale;
            float lbH = 34f * scale;
            float creditH = 22f * scale;
            float gap = 8f * scale;
            float menuStackH =
                logoH + 6f * scale +
                24f * scale +
                profBlockH + profBlockGap +
                rushH + gap +
                qH + gap +
                qH + gap +
                panoH + gap +
                lbH + 6f * scale +
                creditH;
            float y = Mathf.Max(safe.y + 44f * scale, safe.yMax - menuStackH - 4f * scale);

            if (brandLogoTex != null)
            {
                Color logoCol = new Color(1f, 1f, 1f, Mathf.Lerp(0.94f, 0.72f, clampedFade));
                GUI.color = logoCol;
                GUI.DrawTexture(new Rect(x, y, logoW, logoH), brandLogoTex, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
                y += logoH + 6f * scale;
            }
            else
            {
                WebParityHudRenderer.DrawShadowLabel(new Rect(x, y, w, 44f * scale), "aiBA 百分大战",
                    MakeStyle(32f * scale, new Color(0.95f, 0.78f, 0.36f), FontStyle.Bold, TextAnchor.MiddleLeft), 2.5f * scale);
                y += 48f * scale;
            }

            // 4. Plain shadow tagline (NO dark box behind it, exact Web styles.css:230)
            WebParityHudRenderer.DrawShadowLabel(
                new Rect(x, y, w, 20f * scale),
                "对着空气时出手，对着篮筐时杀手",
                MakeStyle(12f * scale, new Color(0.82f, 0.86f, 0.90f, 0.96f), FontStyle.Normal, TextAnchor.MiddleLeft),
                1.5f * scale);
            y += 24f * scale;

            // 5. 1:1 .playerProfile bar (styles.css:236, 330-341)
            if (profH > 1f)
            {
                Rect profRect = new Rect(x, y, w, profH);
                GUI.DrawTexture(profRect, profileBarTex, ScaleMode.StretchToFill);
                float col1W = 84f * scale;
                float btnW = 54f * scale;
                float innerPad = 10f * scale;

                GUI.Label(new Rect(profRect.x + innerPad, profRect.y + 8f * scale, col1W, 13f * scale),
                    "PLAYER", MakeStyle(8.5f * scale, new Color(0.73f, 0.79f, 0.85f), FontStyle.Bold, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(profRect.x + innerPad, profRect.y + 23f * scale, col1W, 22f * scale),
                    "取个球场名", MakeStyle(12.5f * scale, new Color(0.92f, 0.78f, 0.56f), FontStyle.Bold, TextAnchor.MiddleLeft));

                float inputX = profRect.x + innerPad + col1W + 6f * scale;
                float inputW = profRect.width - (innerPad * 2f + col1W + btnW + 14f * scale);
                GUI.Label(new Rect(inputX, profRect.y + 6f * scale, inputW, 12f * scale),
                    "昵称", MakeStyle(8.5f * scale, new Color(0.73f, 0.79f, 0.85f), FontStyle.Bold, TextAnchor.MiddleLeft));
                Rect inputRect = new Rect(inputX, profRect.y + 20f * scale, inputW, 28f * scale);
                WebParityHudRenderer.FillRect(new Rect(inputRect.x - 1f, inputRect.y - 1f, inputRect.width + 2f, inputRect.height + 2f), new Color(0.35f, 0.39f, 0.45f, 0.9f));
                WebParityHudRenderer.FillRect(inputRect, new Color(0.043f, 0.063f, 0.094f, 1f));
                var fieldStyle = MakeStyle(12f * scale, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
                fieldStyle.padding = new RectOffset(8, 6, 0, 0);
                string edited = GUI.TextField(inputRect, playerNickname, 16, fieldStyle);
                if (edited != playerNickname) playerNickname = edited;

                Rect goBtnRect = new Rect(profRect.xMax - innerPad - btnW, profRect.y + 20f * scale, btnW, 28f * scale);
                WebParityHudRenderer.FillRect(goBtnRect, new Color(0.87f, 0.75f, 0.54f, 1f));
                GUI.Label(goBtnRect, "上场", MakeStyle(11.5f * scale, new Color(0.13f, 0.09f, 0.03f), FontStyle.Bold, TextAnchor.MiddleCenter));
                if (GUI.Button(goBtnRect, GUIContent.none, GUIStyle.none))
                {
                    playerNickname = string.IsNullOrWhiteSpace(playerNickname) ? "TigerBro" : playerNickname.Trim();
                    PlayerPrefs.SetString(NicknamePrefKey, playerNickname);
                    // UI-FINISH · 收起动作落盘，重启 App 后仍保持收起。
                    nicknameCollapsed = true;
                    PlayerPrefs.SetInt(NicknameCollapsedKey, 1);
                    PlayerPrefs.Save();
                    profileCollapseStart = Time.unscaledTime;
                }
            }
            else
            {
                // UI-FINISH · 折叠态不是空白：留一枚可点的 PLAYER chip，点一下即展开并把展开态落盘。
                Rect chipRect = new Rect(x, y, Mathf.Min(w * 0.62f, 196f * scale), profChipH);
                WebParityHudRenderer.FillRect(chipRect, new Color(0.043f, 0.063f, 0.094f, 0.72f));
                WebParityHudRenderer.FillRect(new Rect(chipRect.x, chipRect.yMax - 1.5f * scale, chipRect.width, 1.5f * scale),
                    new Color(0.87f, 0.75f, 0.54f, 0.5f));
                GUI.Label(new Rect(chipRect.x + 10f * scale, chipRect.y, chipRect.width - 20f * scale, chipRect.height),
                    $"PLAYER · {playerNickname}  ›", MakeStyle(11f * scale, new Color(0.92f, 0.78f, 0.56f), FontStyle.Bold, TextAnchor.MiddleLeft));
                if (GUI.Button(chipRect, GUIContent.none, GUIStyle.none))
                {
                    nicknameCollapsed = false;
                    PlayerPrefs.SetInt(NicknameCollapsedKey, 0);
                    PlayerPrefs.Save();
                    profileCollapseStart = -1f;
                }
            }
            y += profBlockH + profBlockGap;

            // 6. 1:1 Featured .modeTile.rush.featured (styles.css:255-283: beveled bronze-gold polygon + slanted parallelogram button)
            Rect rushRect = new Rect(x, y, w, rushH);
            GUI.DrawTexture(rushRect, featuredCardTex, ScaleMode.StretchToFill);

            // Top-right small circular 'i' button
            Rect rushInfoRect = new Rect(rushRect.xMax - 28f * scale, rushRect.y + 6f * scale, 22f * scale, 22f * scale);
            GUI.DrawTexture(rushInfoRect, circleInfoGoldTex, ScaleMode.StretchToFill);
            GUI.Label(rushInfoRect, "i", MakeStyle(10.5f * scale, new Color(0.92f, 0.84f, 0.71f), FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GUI.Button(rushInfoRect, GUIContent.none, GUIStyle.none))
                onOpenModeInfo?.Invoke("rackrush");

            float copyX = rushRect.x + 22f * scale;
            float copyW = rushRect.width * 0.56f;
            WebParityHudRenderer.DrawShadowLabel(new Rect(copyX, rushRect.y + 13f * scale, copyW, 16f * scale),
                "街机闯关", MakeStyle(11.5f * scale, new Color(0.90f, 0.75f, 0.51f), FontStyle.Bold, TextAnchor.MiddleLeft), 1f * scale);
            WebParityHudRenderer.DrawShadowLabel(new Rect(copyX, rushRect.y + 31f * scale, copyW, 34f * scale),
                "投篮机挑战", MakeStyle(24f * scale, new Color(0.99f, 0.96f, 0.92f), FontStyle.Bold, TextAnchor.MiddleLeft), 2f * scale);
            GUI.Label(new Rect(copyX, rushRect.y + 68f * scale, copyW + 24f * scale, 24f * scale),
                "连续供球，逐关达标，冲击最高总分。",
                MakeStyle(10.5f * scale, new Color(0.84f, 0.80f, 0.76f), FontStyle.Normal, TextAnchor.UpperLeft, true));

            // Slanted parallelogram metallic gold button (polygon(14% 0, 100% 0, 86% 100%, 0 100%))
            float slantW = 124f * scale;
            float slantH = 48f * scale;
            Rect slantRect = new Rect(rushRect.xMax - slantW - 14f * scale, rushRect.y + 32f * scale, slantW, slantH);
            GUI.DrawTexture(slantRect, goldSlantBtnTex, ScaleMode.StretchToFill);
            GUI.Label(new Rect(slantRect.x, slantRect.y + 5f * scale, slantRect.width, 14f * scale),
                "RACK RUSH", MakeStyle(8.5f * scale, new Color(0.31f, 0.20f, 0.06f), FontStyle.BoldAndItalic, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(slantRect.x, slantRect.y + 18f * scale, slantRect.width, 24f * scale),
                "开始闯关 »", MakeStyle(15.5f * scale, new Color(0.15f, 0.09f, 0.02f), FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GUI.Button(slantRect, GUIContent.none, GUIStyle.none))
                onEnterMode?.Invoke(GameModeKind.RackRushClassic);
            y += rushH + gap;

            // 7. 1:1 .quickModes Mobile Grid (web_01_main_menu.jpg: Row 1 = PERCENT + CLASSIC, Row 2 = full-width DAILY)
            float qGap = 10f * scale;
            float qW = (w - qGap) * 0.5f;

            DrawQuickModeTile(new Rect(x, y, qW, qH), scale, true, "PERCENT", "百分大战", "先到 100",
                () => onEnterMode?.Invoke(GameModeKind.PercentBattle),
                () => onOpenModeInfo?.Invoke("battle"));
            DrawQuickModeTile(new Rect(x + qW + qGap, y, qW, qH), scale, false, "CLASSIC", "三分大赛", "70 秒挑战",
                () => onEnterMode?.Invoke(GameModeKind.ThreePointContest),
                () => onOpenModeInfo?.Invoke("contest"));
            y += qH + gap;

            // Wave2 main path: Web keeps DAILY as a single full-width tile; Free Practice is off the primary path.
            DrawQuickModeTile(new Rect(x, y, w, qH), scale, false, "DAILY", "绝杀时刻", "每天一次",
                () => onEnterMode?.Invoke(GameModeKind.LastShot),
                () => onOpenModeInfo?.Invoke("lastshot"));
            y += qH + gap;

            // 8. 1:1 .panoModeBar (exact web_01_main_menu.jpg: dark navy cyan-bordered card + right square 'i')
            float infoSqW = 34f * scale;
            Rect panoRect = new Rect(x, y, w - infoSqW - 8f * scale, panoH);
            GUI.DrawTexture(panoRect, panoBarTex, ScaleMode.StretchToFill);

            // Small cyan badge "PANORAMIC · 云台环绕" + bold "全景投篮" on line 1, subtitle on line 2
            Rect badgeRect = new Rect(panoRect.x + 12f * scale, panoRect.y + 10f * scale, 128f * scale, 18f * scale);
            WebParityHudRenderer.FillRect(badgeRect, new Color(0.07f, 0.19f, 0.27f, 0.92f));
            GUI.Label(badgeRect, "PANORAMIC · 云台环绕", MakeStyle(8.5f * scale, new Color(0.47f, 0.91f, 1f), FontStyle.Bold, TextAnchor.MiddleCenter));
            WebParityHudRenderer.DrawShadowLabel(
                new Rect(badgeRect.xMax + 8f * scale, panoRect.y + 8f * scale, panoRect.width - badgeRect.width - 28f * scale, 22f * scale),
                "全景投篮", MakeStyle(14.5f * scale, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft), 1.5f * scale);
            GUI.Label(new Rect(panoRect.x + 12f * scale, panoRect.y + 34f * scale, panoRect.width - 20f * scale, 20f * scale),
                "手机随云台转动 · 球场固定 · 绕三分线自由走位出手",
                MakeStyle(9.5f * scale, new Color(0.72f, 0.80f, 0.88f), FontStyle.Normal, TextAnchor.MiddleLeft));
            if (GUI.Button(panoRect, GUIContent.none, GUIStyle.none))
                onEnterMode?.Invoke(GameModeKind.Panoramic);

            Rect panoInfoRect = new Rect(panoRect.xMax + 8f * scale, y, infoSqW, panoH);
            GUI.DrawTexture(panoInfoRect, panoBarTex, ScaleMode.StretchToFill);
            GUI.Label(panoInfoRect, "i", MakeStyle(12f * scale, new Color(0.76f, 0.88f, 0.96f), FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GUI.Button(panoInfoRect, GUIContent.none, GUIStyle.none))
                onOpenModeInfo?.Invoke("panoramic");
            y += panoH + gap;

            // 9. 1:1 .leaderboardDock right-aligned "GLOBAL 全球排行榜 >" (styles.css:321-329)
            float lbW = 166f * scale;
            Rect lbRect = new Rect(x + w - lbW, y, lbW, lbH);
            GUI.DrawTexture(lbRect, leaderboardBtnTex, ScaleMode.StretchToFill);
            GUI.Label(new Rect(lbRect.x + 12f * scale, lbRect.y, 50f * scale, lbH),
                "GLOBAL", MakeStyle(8.5f * scale, new Color(0.68f, 0.75f, 0.82f), FontStyle.Bold, TextAnchor.MiddleLeft));
            GUI.Label(new Rect(lbRect.x + 62f * scale, lbRect.y, 78f * scale, lbH),
                "全球排行榜", MakeStyle(11f * scale, new Color(0.95f, 0.96f, 0.97f), FontStyle.Bold, TextAnchor.MiddleLeft));
            GUI.Label(new Rect(lbRect.xMax - 24f * scale, lbRect.y, 18f * scale, lbH),
                ">", MakeStyle(14f * scale, new Color(0.91f, 0.74f, 0.50f), FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GUI.Button(lbRect, GUIContent.none, GUIStyle.none))
                onOpenLeaderboard?.Invoke();

            // 10. Bottom-right .coverCredit (styles.css:376)
            WebParityHudRenderer.DrawShadowLabel(
                new Rect(x, safe.yMax - 24f * scale, w, 18f * scale),
                $"aiBA PERCENT BATTLE · {AiBABuildVersion.DisplayTag}",
                MakeStyle(9.5f * scale, new Color(0.64f, 0.70f, 0.76f, 0.9f), FontStyle.Normal, TextAnchor.MiddleRight),
                1f * scale);

            GUI.color = prev;
        }

        private static void DrawQuickModeTile(
            Rect r, float scale, bool isPrimary,
            string tag, string title, string sub,
            Action onPlay, Action onInfo)
        {
            GUI.DrawTexture(r, isPrimary ? quickPrimaryTex : quickDefaultTex, ScaleMode.StretchToFill);
            Color accent = isPrimary ? new Color(0.886f, 0.604f, 0.576f) : new Color(0.620f, 0.753f, 0.859f);

            Rect infoRect = new Rect(r.xMax - 24f * scale, r.y + 5f * scale, 19f * scale, 19f * scale);
            GUI.DrawTexture(infoRect, circleInfoSlateTex, ScaleMode.StretchToFill);
            GUI.Label(infoRect, "i", MakeStyle(9f * scale, new Color(0.86f, 0.91f, 0.96f), FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GUI.Button(infoRect, GUIContent.none, GUIStyle.none))
            {
                onInfo?.Invoke();
                return;
            }

            float lx = r.x + r.width * 0.11f;
            float lw = r.width * 0.80f;
            GUI.Label(new Rect(lx, r.y + 9f * scale, lw, 13f * scale),
                tag, MakeStyle(8.5f * scale, accent, FontStyle.Bold, TextAnchor.MiddleLeft));
            WebParityHudRenderer.DrawShadowLabel(new Rect(lx, r.y + 23f * scale, lw, 26f * scale),
                title, MakeStyle(18f * scale, new Color(0.945f, 0.957f, 0.973f), FontStyle.Bold, TextAnchor.MiddleLeft), 1.5f * scale);
            GUI.Label(new Rect(lx, r.y + 51f * scale, lw, 16f * scale),
                sub, MakeStyle(9.5f * scale, new Color(0.74f, 0.79f, 0.84f), FontStyle.Bold, TextAnchor.MiddleLeft));

            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                onPlay?.Invoke();
        }

        private static bool DrawCompactSteelBtn(Rect r, string label, float scale)
        {
            GUI.DrawTexture(r, leaderboardBtnTex, ScaleMode.StretchToFill);
            GUI.Label(r, label, MakeStyle(11f * scale, new Color(0.93f, 0.96f, 1f), FontStyle.Bold, TextAnchor.MiddleCenter));
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static GUIStyle MakeStyle(float fontSize, Color color, FontStyle style, TextAnchor anchor, bool wrap = false)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize)),
                fontStyle = style,
                alignment = anchor,
                wordWrap = wrap,
                normal = { textColor = color }
            };
            Font f = WebParityHudRenderer.GetCjkFont();
            if (f != null) s.font = f;
            return s;
        }

        private static void EnsureAssets()
        {
            if (!brandLogoLoaded)
            {
                brandLogoLoaded = true;
                brandLogoTex = Resources.Load<Texture2D>("AiBA/UI/aiba-percent-battle-logo-v3");
            }
            if (scrimTex != null) return;

            scrimTex = BuildHeroScrimTexture(128, 128);
            topVideoFadeTex = BuildTopVideoFadeTexture(128, 128);
            videoDimTex = BuildVideoVignetteTexture(128, 128);
            // Web .modeTile polygon(0 0, 100% 0, 95% 50%, 100% 100%, 0 100%, 3% 50%)
            featuredCardTex = BuildPolygonCardTexture(512, 160,
                new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.955f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0.03f, 0.5f) },
                new Color(0.188f, 0.157f, 0.118f, 0.80f),
                new Color(0.082f, 0.082f, 0.102f, 0.78f),
                new Color(0.788f, 0.643f, 0.420f, 0.95f),
                new Color(0.957f, 0.824f, 0.612f, 0.65f));
            // Web .modePlay polygon(14% 0, 100% 0, 86% 100%, 0 100%)
            goldSlantBtnTex = BuildPolygonCardTexture(256, 96,
                new Vector2[] { new Vector2(0.14f, 0f), new Vector2(1f, 0f), new Vector2(0.86f, 1f), new Vector2(0f, 1f) },
                new Color(1.000f, 0.941f, 0.804f, 1f),
                new Color(0.741f, 0.533f, 0.282f, 1f),
                new Color(1.000f, 0.984f, 0.910f, 0.88f),
                new Color(1.000f, 0.984f, 0.910f, 0.85f));
            // Web .quickMode.primary polygon(0 0, 100% 0, 92% 100%, 0 100%, 7% 50%)
            Vector2[] quickPoly = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.92f, 1f), new Vector2(0f, 1f), new Vector2(0.065f, 0.5f) };
            quickPrimaryTex = BuildPolygonCardTexture(256, 120, quickPoly,
                new Color(0.208f, 0.141f, 0.165f, 0.78f),
                new Color(0.067f, 0.098f, 0.137f, 0.74f),
                new Color(0.886f, 0.604f, 0.576f, 0.82f),
                new Color(0.886f, 0.604f, 0.576f, 0.72f));
            quickDefaultTex = BuildPolygonCardTexture(256, 120, quickPoly,
                new Color(0.106f, 0.149f, 0.196f, 0.78f),
                new Color(0.067f, 0.098f, 0.137f, 0.74f),
                new Color(0.620f, 0.753f, 0.859f, 0.75f),
                new Color(0.620f, 0.753f, 0.859f, 0.62f));
            // Sharp rectangular cards
            Vector2[] rectPoly = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            profileBarTex = BuildPolygonCardTexture(256, 80, rectPoly,
                new Color(0.114f, 0.133f, 0.169f, 0.80f),
                new Color(0.047f, 0.067f, 0.098f, 0.76f),
                new Color(0.318f, 0.325f, 0.353f, 0.95f),
                new Color(0.914f, 0.867f, 0.800f, 0.25f));
            panoBarTex = BuildPolygonCardTexture(256, 80, rectPoly,
                new Color(0.045f, 0.086f, 0.135f, 0.80f),
                new Color(0.032f, 0.056f, 0.096f, 0.76f),
                new Color(0.240f, 0.380f, 0.520f, 0.85f),
                new Color(0.467f, 0.906f, 1.000f, 0.35f));
            leaderboardBtnTex = BuildPolygonCardTexture(192, 48, rectPoly,
                new Color(0.125f, 0.169f, 0.216f, 0.82f),
                new Color(0.071f, 0.102f, 0.145f, 0.78f),
                new Color(0.325f, 0.376f, 0.439f, 0.92f),
                new Color(0.875f, 0.922f, 0.984f, 0.22f));
            gearBtnTex = BuildGearButtonTexture(96);
            circleInfoGoldTex = BuildCircleBadgeTexture(48, new Color(0.106f, 0.090f, 0.082f, 0.96f), new Color(0.569f, 0.459f, 0.286f, 0.95f));
            circleInfoSlateTex = BuildCircleBadgeTexture(48, new Color(0.078f, 0.114f, 0.153f, 0.96f), new Color(0.349f, 0.420f, 0.506f, 0.95f));
        }

        /// <summary>
        /// Computes Web CSS object-fit:cover + object-position:(focusX, focusY) normalized UV crop rect.
        /// Defaults to Web mobile @media (max-width:820px) styles.css:518 (62% center).
        /// </summary>
        public static Rect ComputeCoverUvRect(float texW, float texH, float destW, float destH, float focusX = 0.62f, float focusY = 0.5f)
        {
            if (texW <= 0f || texH <= 0f || destW <= 0f || destH <= 0f)
                return new Rect(0f, 0f, 1f, 1f);

            float texAspect = texW / texH;
            float destAspect = destW / destH;
            float fx = Mathf.Clamp01(focusX);
            float fy = Mathf.Clamp01(focusY);

            if (texAspect > destAspect)
            {
                float uvW = Mathf.Clamp01(destAspect / texAspect);
                float uvX = (1f - uvW) * fx;
                return new Rect(uvX, 0f, uvW, 1f);
            }

            float uvH = Mathf.Clamp01(texAspect / destAspect);
            float uvY = (1f - uvH) * (1f - fy);
            return new Rect(0f, uvY, 1f, uvH);
        }

        private static void DrawCoverCropped(Rect dest, Texture tex, float focusX, float focusY)
        {
            if (tex == null || dest.width <= 0f || dest.height <= 0f) return;
            Rect uv = ComputeCoverUvRect(tex.width, tex.height, dest.width, dest.height, focusX, focusY);
            float drawW = dest.width / Mathf.Max(1e-4f, uv.width);
            float drawH = dest.height / Mathf.Max(1e-4f, uv.height);
            float drawX = -uv.x * drawW;
            float topClip = Mathf.Max(0f, 1f - uv.y - uv.height);
            float drawY = -topClip * drawH;
            GUI.BeginGroup(dest);
            GUI.DrawTexture(new Rect(drawX, drawY, drawW, drawH), tex, ScaleMode.StretchToFill, true);
            GUI.EndGroup();
        }

        /// <summary>
        /// D-04 · Fits cover video/image to full screen width, top-aligned at y=0, capped at 50% screen height.
        /// </summary>
        public static Rect ComputeTopFitVideoRect(float texW, float texH, float screenW, float screenH)
        {
            if (screenW <= 0f || screenH <= 0f)
                return new Rect(0f, 0f, 0f, 0f);
            float aspectHOverW = (texW > 0f && texH > 0f) ? (texH / texW) : (9f / 16f);
            float h = Mathf.Min(screenW * aspectHOverW, screenH * 0.50f);
            return new Rect(0f, 0f, screenW, h);
        }

        // UI-FINISH · 首页视频压暗：柔和藏青暗角贴图（中心 14% → 四角 40% 不透明度），
        // 纯 UI 层叠加，用来把视频对比度压到 Web 原版观感，不涉及 shader / 材质 / 渲染管线。
        private static Texture2D BuildVideoVignetteTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            float navyR = 0.043f, navyG = 0.086f, navyB = 0.184f;
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float r = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) / 1.4142136f);
                    float a = Mathf.Lerp(0.14f, 0.40f, r * r);
                    px[y * w + x] = new Color(navyR, navyG, navyB, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildTopVideoFadeTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1); // 0 bottom edge of video, 1 top edge
                // Wave2 full-bleed: keep the mid screen readable, darken the lower band just enough for the
                // translucent menu stack, and add a light top scrim under the gear / version chrome.
                float bottomFade = ny < 0.62f
                    ? Mathf.Lerp(0.88f, 0f, Mathf.SmoothStep(0f, 1f, ny / 0.62f))
                    : 0f;
                float topFade = ny > 0.88f ? Mathf.SmoothStep(0f, 0.40f, (ny - 0.88f) / 0.12f) : 0f;

                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    // Extra corner dissolve to mask bottom-right AI generator watermarks
                    float cornerX = nx > 0.70f ? Mathf.SmoothStep(0f, 1f, (nx - 0.70f) / 0.14f) : 0f;
                    float cornerY = ny < 0.34f ? Mathf.SmoothStep(1f, 0f, ny / 0.34f) : 0f;
                    float cornerMask = cornerX * cornerY;
                    float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(bottomFade, topFade), cornerMask));
                    px[y * w + x] = new Color(3f / 255f, 5f / 255f, 9f / 255f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildHeroScrimTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1); // 0 bottom, 1 top
                // Web styles.css:223 @media(max-width:820px) .coverHero:after:
                // linear-gradient(0deg, rgba(3,5,9,.79), rgba(3,5,9,.22) 46%, transparent 74%)
                float bottomAlpha;
                if (ny <= 0.46f)
                    bottomAlpha = Mathf.Lerp(0.79f, 0.22f, ny / 0.46f);
                else if (ny < 0.74f)
                    bottomAlpha = Mathf.Lerp(0.22f, 0f, (ny - 0.46f) / 0.28f);
                else
                    bottomAlpha = 0f;

                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1); // 0 left, 1 right
                    // Web styles.css:222 @media(max-width:820px) .coverHero:before:
                    // linear-gradient(90deg, rgba(3,5,9,.68), rgba(3,5,9,.35) 48%, rgba(3,5,9,.08))
                    float leftAlpha = nx <= 0.48f
                        ? Mathf.Lerp(0.68f, 0.35f, nx / 0.48f)
                        : Mathf.Lerp(0.35f, 0.08f, (nx - 0.48f) / 0.52f);

                    float a = Mathf.Clamp01(1f - (1f - leftAlpha) * (1f - bottomAlpha));
                    px[y * w + x] = new Color(3f / 255f, 5f / 255f, 9f / 255f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildPolygonCardTexture(
            int w, int h, Vector2[] normPolyTopDown,
            Color surfaceA, Color surfaceB, Color borderColor, Color topSpecular)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            var poly = new Vector2[normPolyTopDown.Length];
            for (int i = 0; i < normPolyTopDown.Length; i++)
                poly[i] = new Vector2(normPolyTopDown[i].x * (w - 1), (1f - normPolyTopDown[i].y) * (h - 1));

            float borderPx = Mathf.Max(1.6f, Mathf.Min(w, h) * 0.018f);
            for (int y = 0; y < h; y++)
            {
                float nyTop = 1f - (y / (float)(h - 1));
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float sd = SignedDistToPolygon(new Vector2(x, y), poly); // negative = inside
                    float alpha = Mathf.Clamp01(0.5f - sd);
                    if (alpha <= 0.002f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    float gradT = Mathf.Clamp01(nx * 0.62f + nyTop * 0.38f);
                    Color col = Color.Lerp(surfaceA, surfaceB, gradT);
                    if (nyTop < 0.035f && nx > 0.04f && nx < 0.68f)
                        col = Color.Lerp(col, topSpecular, topSpecular.a * (1f - nyTop / 0.035f));
                    float borderMask = Mathf.Clamp01((sd + borderPx) / 1.2f);
                    col = Color.Lerp(col, borderColor, borderMask);
                    col.a *= alpha;
                    px[y * w + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildGearButtonTexture(int size)
        {
            Vector2[] rectPoly = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            Texture2D tex = BuildPolygonCardTexture(size, size, rectPoly,
                new Color(0.055f, 0.078f, 0.118f, 0.90f),
                new Color(0.035f, 0.050f, 0.080f, 0.92f),
                new Color(0.32f, 0.39f, 0.48f, 0.85f),
                new Color(1f, 1f, 1f, 0.12f));
            Color[] px = tex.GetPixels();
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.28f;
            float rBase = size * 0.21f;
            float rHole = size * 0.10f;
            Color iconCol = new Color(0.86f, 0.91f, 0.96f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float toothWave = Mathf.Clamp01((Mathf.Cos(ang * 8f) - 0.15f) * 3.5f);
                    float gearR = Mathf.Lerp(rBase, rOuter, toothWave);
                    float outerAlpha = Mathf.Clamp01((gearR - dist) * 1.4f + 0.5f);
                    float holeAlpha = Mathf.Clamp01((dist - rHole) * 1.4f + 0.5f);
                    float mask = outerAlpha * holeAlpha;
                    if (mask > 0.01f)
                    {
                        Color bg = px[y * size + x];
                        px[y * size + x] = Color.Lerp(bg, iconCol, mask);
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCircleBadgeTexture(int size, Color fill, Color border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            float r = half - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0.002f) { px[y * size + x] = Color.clear; continue; }
                    float b = Mathf.Clamp01((d + 2.2f) / 1.2f);
                    Color c = Color.Lerp(fill, border, b);
                    c.a *= a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static float SignedDistToPolygon(Vector2 p, Vector2[] poly)
        {
            float minDistSq = float.MaxValue;
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[j];
                Vector2 b = poly[i];
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                Vector2 proj = a + ab * t;
                float dSq = (p - proj).sqrMagnitude;
                if (dSq < minDistSq) minDistSq = dSq;

                if (((a.y > p.y) != (b.y > p.y)) &&
                    (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-6f) + a.x))
                {
                    inside = !inside;
                }
            }
            float dist = Mathf.Sqrt(minDistSq);
            return inside ? -dist : dist;
        }
    }
}
