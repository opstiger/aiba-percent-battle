using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// 1:1 code-level port of frozen Web index.html + styles.css + src/ui/menu.js
    /// for In-Game HUD (#hudRound, #hudTimer, #hudScore, #hudRack/#hudDots, #courtTools,
    /// #hudStreak, #battleScore, #hint), Result Scorecard (.resultScoreHero, .resultStamp,
    /// .resultStatGrid, .scoreQuote), 7-Flagship Venue Picker, and Web Cover Menu.
    /// </summary>
    public static class WebParityHudRenderer
    {
        // Exact Web styles.css palette
        public static readonly Color Gold = new Color(1.00f, 0.824f, 0.247f, 1f);        // #ffd23f
        public static readonly Color LegendGold = new Color(1.00f, 0.843f, 0.00f, 1f);   // #ffd700
        public static readonly Color NeonGreen = new Color(0.486f, 0.988f, 0.420f, 1f);  // #7CFC6B
        public static readonly Color HudCyan = new Color(0.624f, 0.820f, 1.00f, 1f);     // #9fd1ff
        public static readonly Color AlertRed = new Color(1.00f, 0.251f, 0.251f, 1f);    // #ff4040
        public static readonly Color OppCoral = new Color(1.00f, 0.553f, 0.478f, 1f);    // #ff8d7a
        public static readonly Color StreakOrange = new Color(1.00f, 0.482f, 0.110f, 1f);// #ff7b1c
        public static readonly Color BallOrange = new Color(0.910f, 0.467f, 0.118f, 1f); // #e8771e
        public static readonly Color BallGold = new Color(1.00f, 0.812f, 0.180f, 1f);    // #ffcf2e
        public static readonly Color BallUsed = new Color(0.20f, 0.20f, 0.20f, 0.52f);   // #333

        public static readonly VenuePresetKind[] FlagshipSevenVenues =
        {
            VenuePresetKind.Indoor,         // NBA 球馆
            VenuePresetKind.Theater90s,     // 复古球馆
            VenuePresetKind.LunarCrater,    // 月球陨石坑
            VenuePresetKind.FlowerCourt,    // 天山鲜花球馆
            VenuePresetKind.WalkingCastle,  // 哈尔的移动城堡
            VenuePresetKind.Rainforest,     // 热带雨林
            VenuePresetKind.ChristmasEve    // 圣诞球馆
        };

        private static Texture2D cachedLogo;
        private static bool logoLoaded;
        private static Font cachedCjkFont;
        private static bool cjkFontTried;

        public static Font GetCjkFont()
        {
            if (!cjkFontTried)
            {
                cjkFontTried = true;
                // Static bundled TTF asset loaded via Resources is safe in Unity 6 IMGUI
                // (unlike Font.CreateDynamicFontFromOSFont which corrupts the glyph atlas)
                // and guarantees zero missing CJK glyphs (□) on real iOS / iOS Simulator.
                cachedCjkFont = Resources.Load<Font>("AiBA/Fonts/AiBA-CJK");
            }
            return cachedCjkFont;
        }

        public static Texture2D GetBrandLogo()
        {
            if (!logoLoaded)
            {
                logoLoaded = true;
                cachedLogo = Resources.Load<Texture2D>("AiBA/UI/aiba-percent-battle-logo-v3");
            }
            return cachedLogo;
        }

        public static void DrawShadowLabel(Rect rect, string text, GUIStyle style, float shadowPx = 2f)
        {
            Font f = GetCjkFont();
            if (f != null && style.font == null) style.font = f;
            Color orig = style.normal.textColor;
            var shadowRect = new Rect(rect.x + shadowPx, rect.y + shadowPx, rect.width, rect.height);
            style.normal.textColor = new Color(0f, 0f, 0f, orig.a * 0.92f);
            GUI.Label(shadowRect, text, style);
            style.normal.textColor = orig;
            GUI.Label(rect, text, style);
        }

        public static void FillRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        public static void DrawBorderedBox(Rect r, Color fill, Color border, float borderPx = 1.5f)
        {
            // Hard drop shadow (Web styles.css 3px 3px 0 rgba(0,0,0,0.65))
            FillRect(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), new Color(0f, 0f, 0f, 0.62f));
            FillRect(r, border);
            FillRect(new Rect(r.x + borderPx, r.y + borderPx, r.width - borderPx * 2f, r.height - borderPx * 2f), fill);
        }

        public static bool DrawCourtToolButton(Rect r, string label, float scale, bool highlight = false,
            AiBAVectorGlyphs.Glyph glyph = AiBAVectorGlyphs.Glyph.None, float hitPad = 0f)
        {
            Color border = highlight ? Gold : new Color(0.61f, 0.72f, 0.82f, 0.48f);
            Color fill = new Color(0.02f, 0.03f, 0.055f, 0.76f);
            DrawBorderedBox(r, fill, border, Mathf.Max(1.5f, 1.5f * scale));
            var st = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(11.5f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.93f, 0.97f, 1f, 1f) }
            };
            DrawShadowLabel(r, label, st, 1.2f * scale);
            if (glyph != AiBAVectorGlyphs.Glyph.None)
            {
                float gs = Mathf.Min(r.height * 0.52f, 16f * scale);
                AiBAVectorGlyphs.Draw(new Rect(r.x + 6f * scale, r.y + (r.height - gs) * 0.5f, gs, gs), glyph,
                    highlight ? Gold : new Color(0.93f, 0.97f, 1f, 1f));
            }
            // M31-4 · iPhone taps are fat: keep the Web visual size but extend the IMGUI hit rect.
            Rect hit = hitPad > 0f
                ? new Rect(r.x - hitPad, r.y - hitPad, r.width + hitPad * 2f, r.height + hitPad * 2f)
                : r;
            return GUI.Button(hit, GUIContent.none, GUIStyle.none);
        }

        /// <summary>
        /// Draws the 1:1 Web In-Game HUD (#hudRound, #hudTimer/#battleScore, #hudScore,
        /// #hudRack/#hudDots, #hudStreak, #courtTools, #hint).
        /// </summary>
        public static void DrawInGameHud(
            Rect safeGui,
            float scale,
            GameModeKind activeMode,
            string modeHeader,
            string modeSub,
            string timerText,
            bool timerLow,
            string scoreMainText,
            string scoreSubText,
            int rackStockLeft,
            bool showRackDots,
            string spotLabel,
            int streak,
            bool isPercentBattle,
            int myBattleScore,
            int oppBattleScore,
            string camLabel,
            bool isMuted,
            string bottomHint,
            Action onCycleCam,
            Action onToggleMute,
            Action onPause,
            float bottomHintAlpha = 1f)
        {
            float pad = 12f * scale;
            float topY = safeGui.y + 10f * scale;

            // 1. Top-Left: #hudRound (cyan #9fd1ff with hard black shadow)
            var roundStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = HudCyan }
            };
            DrawShadowLabel(new Rect(safeGui.x + pad, topY, 175f * scale, 22f * scale), modeHeader, roundStyle, 2f * scale);

            var subStyle = new GUIStyle(roundStyle)
            {
                fontSize = Mathf.RoundToInt(11f * scale),
                normal = { textColor = new Color(0.86f, 0.90f, 0.96f, 0.95f) }
            };
            DrawShadowLabel(new Rect(safeGui.x + pad, topY + 19f * scale, 185f * scale, 20f * scale), modeSub, subStyle, 1.5f * scale);

            // 2. Top-Center: #battleScore (Percent Battle) OR #hudTimer (all other modes)
            if (isPercentBattle)
            {
                float bw = Mathf.Min(224f * scale, safeGui.width * 0.54f);
                float bh = 54f * scale;
                Rect bsRect = new Rect(safeGui.center.x - bw * 0.5f, topY - 2f * scale, bw, bh);
                DrawBorderedBox(bsRect, new Color(0.02f, 0.03f, 0.063f, 0.78f), Color.black, 2f * scale);

                var scoreRowStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(16f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                var meStyle = new GUIStyle(scoreRowStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = NeonGreen } };
                var oppStyle = new GUIStyle(scoreRowStyle) { alignment = TextAnchor.MiddleLeft, normal = { textColor = OppCoral } };
                var vsStyle = new GUIStyle(scoreRowStyle) { fontSize = Mathf.RoundToInt(11f * scale), normal = { textColor = new Color(0.60f, 0.67f, 0.73f) } };

                float rowY = bsRect.y + 4f * scale;
                DrawShadowLabel(new Rect(bsRect.x + 8f * scale, rowY, bw * 0.38f, 24f * scale), $"你 {myBattleScore}", meStyle, 1.5f * scale);
                DrawShadowLabel(new Rect(bsRect.center.x - 16f * scale, rowY, 32f * scale, 24f * scale), "VS", vsStyle, 1f * scale);
                DrawShadowLabel(new Rect(bsRect.center.x + 16f * scale, rowY, bw * 0.38f, 24f * scale), $"{oppBattleScore} 对手", oppStyle, 1.5f * scale);

                // #bsRace dual progress bar
                float raceW = bw - 24f * scale;
                float raceX = bsRect.x + 12f * scale;
                float raceY = bsRect.y + 31f * scale;
                float raceH = 6f * scale;
                FillRect(new Rect(raceX, raceY, raceW, raceH), new Color(1f, 1f, 1f, 0.14f));
                FillRect(new Rect(raceX, raceY, raceW * Mathf.Clamp01(oppBattleScore / 100f), raceH), new Color(OppCoral.r, OppCoral.g, OppCoral.b, 0.65f));
                FillRect(new Rect(raceX, raceY, raceW * Mathf.Clamp01(myBattleScore / 100f), raceH), new Color(NeonGreen.r, NeonGreen.g, NeonGreen.b, 0.92f));

                var bsTimeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(10.5f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Gold }
                };
                DrawShadowLabel(new Rect(bsRect.x, bsRect.y + 39f * scale, bw, 14f * scale), timerText, bsTimeStyle, 1f * scale);
            }
            else
            {
                bool blinkOff = timerLow && Mathf.FloorToInt(Time.unscaledTime * 4f) % 2 == 1;
                var timerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(32f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperCenter,
                    normal = { textColor = timerLow ? new Color(AlertRed.r, AlertRed.g, AlertRed.b, blinkOff ? 0.35f : 1f) : Gold }
                };
                DrawShadowLabel(new Rect(safeGui.center.x - 80f * scale, topY - 4f * scale, 160f * scale, 38f * scale), timerText, timerStyle, 3f * scale);
            }

            // 3. Top-Right: #hudScore (neon green #7CFC6B big number + 得分 PTS)
            var scoreBigStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(29f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperRight,
                normal = { textColor = NeonGreen }
            };
            var scoreSmStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(10.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperRight,
                normal = { textColor = new Color(0.75f, 0.78f, 0.82f, 1f) }
            };
            DrawShadowLabel(new Rect(safeGui.xMax - pad - 110f * scale, topY - 2f * scale, 110f * scale, 34f * scale), scoreMainText, scoreBigStyle, 2.5f * scale);
            DrawShadowLabel(new Rect(safeGui.xMax - pad - 110f * scale, topY + 30f * scale, 110f * scale, 16f * scale), scoreSubText, scoreSmStyle, 1.5f * scale);

            // 4. Below Top-Center Timer: #hudRack + #hudDots (exact Web mobile styles.css:566: 9px/1.5px, gap 5px; 7 dots for Battle, 5 for Contest/RackRush)
            if (showRackDots)
            {
                float rackY = topY + (isPercentBattle ? 58f : 44f) * scale;
                var rackStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(12f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                };
                DrawShadowLabel(new Rect(safeGui.center.x - 100f * scale, rackY, 200f * scale, 18f * scale), LocalizeSpotLabel(spotLabel), rackStyle, 2f * scale);

                int dotCount = isPercentBattle ? 7 : 5;
                float dotSize = 9f * scale;
                float dotGap = 5f * scale;
                float totalW = dotCount * dotSize + (dotCount - 1) * dotGap;
                float startX = safeGui.center.x - totalW * 0.5f;
                float dotY = rackY + 20f * scale;
                int clampedLeft = Mathf.Clamp(rackStockLeft, 0, dotCount);
                for (int i = 0; i < dotCount; i++)
                {
                    bool available = isPercentBattle ? true : i >= (dotCount - clampedLeft);
                    bool isMoney = isPercentBattle ? (i == 1 || i == 5) : (i == dotCount - 1);
                    Rect dotRect = new Rect(startX + i * (dotSize + dotGap), dotY, dotSize, dotSize);
                    FillRect(dotRect, Color.black);
                    float b = Mathf.Max(1.2f, 1.5f * scale);
                    Color inner = available ? (isMoney ? BallGold : BallOrange) : BallUsed;
                    FillRect(new Rect(dotRect.x + b, dotRect.y + b, dotRect.width - b * 2f, dotRect.height - b * 2f), inner);
                }
            }

            // 4.5 #heroTag (Web index.html:71 + styles.css:125: pulsing gold HERO BALL tag when streak >= 3)
            if (streak >= 3)
            {
                float blinkAlpha = Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? 1f : 0.35f;
                var heroStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(14f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = new Color(Gold.r, Gold.g, Gold.b, blinkAlpha) }
                };
                DrawShadowLabel(new Rect(safeGui.center.x - 120f * scale, topY + 84f * scale, 240f * scale, 22f * scale),
                    "★ 英雄时刻 HERO BALL", heroStyle, 2f * scale);
            }

            // 5. Left-Middle: #hudStreak (🔥 x3 when streak >= 2)
            if (streak >= 2)
            {
                var streakStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(20f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = StreakOrange }
                };
                // 火焰图标走矢量自绘：打包 TTF 无 U+1F525 字形，直接写 emoji 会渲染成空心方框 □
                float flameSize = 22f * scale;
                float flameY = safeGui.center.y - 24f * scale + (32f * scale - flameSize) * 0.5f;
                AiBAVectorGlyphs.Draw(new Rect(safeGui.x + pad, flameY, flameSize, flameSize), AiBAVectorGlyphs.Glyph.Flame, StreakOrange);
                float flameW = flameSize + 4f * scale;
                DrawShadowLabel(new Rect(safeGui.x + pad + flameW, safeGui.center.y - 24f * scale, 120f * scale, 32f * scale), $"x{streak}", streakStyle, 2f * scale);
            }

            // 6. Right-Side Vertical #courtTools (Web mobile styles.css:557-560: compact 38x38 icon buttons, right:10px)
            float toolW = 38f * scale;
            float toolH = 38f * scale;
            float toolGap = 7f * scale;
            float toolX = safeGui.xMax - 10f * scale - toolW;
            float toolY = topY + 50f * scale;
            // M31-4 · Pause sits in the first (top-most) slot so a corner tap can never miss it, and
            // its IMGUI hit rect is padded well past the 38pt Web visual. The old layout buried it in
            // the third slot with an exact-size hit rect, which is why real taps never opened the panel.
            if (onPause != null)
            {
                if (DrawCourtToolButton(new Rect(toolX, toolY, toolW, toolH), "Ⅱ", scale, hitPad: 8f * scale))
                    onPause.Invoke();
                toolY += toolH + toolGap;
            }
            if (onCycleCam != null)
            {
                string camIcon = camLabel == "第一人称" ? "1P" : (camLabel == "广播视角" ? "TV" : "3P");
                if (DrawCourtToolButton(new Rect(toolX, toolY, toolW, toolH), camIcon, scale, hitPad: 3f * scale))
                    onCycleCam.Invoke();
                toolY += toolH + toolGap;
            }
            if (onToggleMute != null)
            {
                if (DrawCourtToolButton(new Rect(toolX, toolY, toolW, toolH), isMuted ? "静" : "音", scale, highlight: isMuted, hitPad: 3f * scale))
                    onToggleMute.Invoke();
                toolY += toolH + toolGap;
            }

            // 7. Bottom #hint (Web styles.css:54 + :959 html[data-hint-learned="1"] fade out)
            if (!string.IsNullOrEmpty(bottomHint) && bottomHintAlpha > 0.01f)
            {
                var hintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(12f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.LowerCenter,
                    wordWrap = true,
                    normal = { textColor = new Color(0.88f, 0.90f, 0.94f, 0.95f * Mathf.Clamp01(bottomHintAlpha)) }
                };
                DrawShadowLabel(new Rect(safeGui.x + pad, safeGui.yMax - 38f * scale, safeGui.width - pad * 2f, 24f * scale), bottomHint, hintStyle, 2f * scale);
            }
        }

        /// <summary>
        /// 1:1 Web src/modes/last-shot/sequence.js:43-59 + styles.css:36-44, 537-543 (.lsScoreBox).
        /// Renders top-left broadcast scoreboard box for 5v5 Last Shot + daily lock status underneath.
        /// </summary>
        public static void DrawLastShotScoreBox(
            Rect safeGui,
            float scale,
            string homeLabel,
            int homeScore,
            string awayLabel,
            int awayScore,
            string dailyBadgeText,
            bool isOfficialDaily)
        {
            float pad = 10f * scale;
            float topY = safeGui.y + 10f * scale;
            float boxW = Mathf.Clamp(118f * scale, 92f * scale, safeGui.width * 0.34f);
            float boxH = 54f * scale;
            Rect box = new Rect(safeGui.x + pad, topY, boxW, boxH);
            DrawBorderedBox(box, new Color(0.039f, 0.055f, 0.094f, 0.90f), new Color(0.157f, 0.216f, 0.314f, 0.95f), 1.5f * scale);

            var homeNameSt = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.494f, 0.906f, 1f, 1f) } // #7ee7ff
            };
            var awayNameSt = new GUIStyle(homeNameSt)
            {
                normal = { textColor = new Color(0.804f, 0.839f, 0.890f, 1f) } // #cdd6e3
            };
            var homeNumSt = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Gold } // #ffd23f
            };
            var awayNumSt = new GUIStyle(homeNumSt)
            {
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = OppCoral } // #ff8d7a
            };
            var sepSt = new GUIStyle(homeNameSt)
            {
                fontSize = Mathf.RoundToInt(12f * scale),
                normal = { textColor = new Color(0.333f, 0.400f, 0.494f, 1f) } // #55667e
            };

            float halfW = box.width * 0.5f;
            GUI.Label(new Rect(box.x + 3f * scale, box.y + 3f * scale, halfW - 6f * scale, 13f * scale), homeLabel, homeNameSt);
            GUI.Label(new Rect(box.center.x + 3f * scale, box.y + 3f * scale, halfW - 6f * scale, 13f * scale), awayLabel, awayNameSt);

            float numY = box.y + 16f * scale;
            DrawShadowLabel(new Rect(box.x + 4f * scale, numY, halfW - 10f * scale, 20f * scale), homeScore.ToString(), homeNumSt, 1f * scale);
            GUI.Label(new Rect(box.center.x - 6f * scale, numY, 12f * scale, 20f * scale), ":", sepSt);
            DrawShadowLabel(new Rect(box.center.x + 6f * scale, numY, halfW - 10f * scale, 20f * scale), awayScore.ToString(), awayNumSt, 1f * scale);

            int diff = awayScore - homeScore;
            string statusText = diff > 0 ? $"落后 {diff} 分" : (diff == 0 ? "平分 · 绝杀一投" : "反超领先！");
            Color statusColor = diff > 0 ? OppCoral : (diff == 0 ? Gold : NeonGreen);
            var stStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9.2f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = statusColor }
            };
            GUI.Label(new Rect(box.x + 2f * scale, box.y + 37f * scale, box.width - 4f * scale, 14f * scale), $"★ {statusText} ★", stStyle);

            if (!string.IsNullOrEmpty(dailyBadgeText))
            {
                var dailySt = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(9.5f * scale),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft,
                    normal = { textColor = isOfficialDaily ? Gold : new Color(0.68f, 0.78f, 0.90f, 0.95f) }
                };
                DrawShadowLabel(new Rect(box.x, box.yMax + 3f * scale, 160f * scale, 16f * scale), dailyBadgeText, dailySt, 1.5f * scale);
            }
        }

        /// <summary>
        /// Draws the 1:1 Web Result Scorecard (.resultScoreHero + .resultStamp + .resultStatGrid + .scoreQuote).
        /// </summary>
        public static void DrawResultScorecard(
            Rect safeGui,
            float scale,
            string modeLabel,
            string rankLetter,
            string rankTitle,
            int totalScore,
            int makes,
            int attempts,
            int bestStreak,
            string subHeadline,
            List<(string label, Action action)> buttons)
        {
            // Dark scrim
            FillRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.015f, 0.024f, 0.047f, 0.78f));

            Color tierColor = rankLetter switch
            {
                "S" => LegendGold,
                "A" => new Color(0.85f, 0.88f, 0.91f, 1f), // Silver
                "B" => new Color(0.78f, 0.54f, 0.27f, 1f), // Bronze
                _ => new Color(0.50f, 0.84f, 0.91f, 1f)    // Steel
            };

            float w = Mathf.Min(safeGui.width - 28f * scale, 356f * scale);
            float btnRowH = 44f * scale;
            float btnGap = 8f * scale;
            float h = Mathf.Min(safeGui.height - 32f * scale, (336f + buttons.Count * 52f) * scale);
            Rect card = new Rect(safeGui.center.x - w * 0.5f, safeGui.center.y - h * 0.5f, w, h);
            DrawBorderedBox(card, new Color(0.067f, 0.075f, 0.082f, 0.97f), tierColor, 2.5f * scale);

            float inset = 16f * scale;
            float innerW = w - inset * 2f;
            float y = card.y + 14f * scale;

            // .resultModeLine
            var modeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = tierColor }
            };
            DrawShadowLabel(new Rect(card.x + inset, y, innerW, 22f * scale), modeLabel, modeStyle, 2f * scale);
            y += 24f * scale;

            // .resultScoreHero big score value
            var bigScoreStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(64f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = tierColor }
            };
            DrawShadowLabel(new Rect(card.x + inset, y, innerW, 72f * scale), totalScore.ToString(), bigScoreStyle, 4f * scale);
            y += 72f * scale;

            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.82f, 0.78f, 0.67f, 1f) }
            };
            DrawShadowLabel(new Rect(card.x + inset, y, innerW, 18f * scale), subHeadline, labelStyle, 1.5f * scale);
            y += 24f * scale;

            // .resultStamp framed badge
            Rect stampRect = new Rect(card.x + inset + 16f * scale, y, innerW - 32f * scale, 34f * scale);
            DrawBorderedBox(stampRect, new Color(0.07f, 0.08f, 0.08f, 0.85f), tierColor, 2.5f * scale);
            var stampStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = tierColor }
            };
            DrawShadowLabel(stampRect, $"RANK {rankLetter} · {rankTitle}", stampStyle, 2f * scale);
            y += 44f * scale;

            // .resultStatGrid (3 columns: MADE | FG% | STREAK)
            float acc = attempts > 0 ? (makes * 100f) / attempts : 0f;
            float colGap = 6f * scale;
            float colW = (innerW - colGap * 2f) / 3f;
            float statH = 52f * scale;
            string[] statVals = { $"{makes}/{attempts}", $"{acc:F0}%", $"x{bestStreak}" };
            string[] statKeys = { "命中 MADE", "命中率 FG%", "最高连中" };
            var statValStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = tierColor }
            };
            var statKeyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.65f, 0.72f, 0.79f, 1f) }
            };
            for (int i = 0; i < 3; i++)
            {
                Rect cell = new Rect(card.x + inset + i * (colW + colGap), y, colW, statH);
                DrawBorderedBox(cell, new Color(0.10f, 0.12f, 0.14f, 0.88f), new Color(1f, 1f, 1f, 0.14f), 1f);
                DrawShadowLabel(new Rect(cell.x, cell.y + 6f * scale, cell.width, 24f * scale), statVals[i], statValStyle, 1.5f * scale);
                GUI.Label(new Rect(cell.x, cell.y + 30f * scale, cell.width, 16f * scale), statKeys[i], statKeyStyle);
            }
            y += statH + 12f * scale;

            // .scoreQuote (gold left accent bar)
            Rect quoteRect = new Rect(card.x + inset, y, innerW, 48f * scale);
            FillRect(quoteRect, new Color(0.10f, 0.11f, 0.11f, 0.96f));
            FillRect(new Rect(quoteRect.x, quoteRect.y, 4f * scale, quoteRect.height), LegendGold);
            var quoteTagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = LegendGold }
            };
            var quoteBodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11.5f * scale),
                normal = { textColor = new Color(0.92f, 0.94f, 0.96f, 1f) }
            };
            GUI.Label(new Rect(quoteRect.x + 10f * scale, quoteRect.y + 5f * scale, innerW - 16f * scale, 14f * scale), "POST GAME CODE", quoteTagStyle);
            string quoteText = rankLetter == "S" ? "手感发烫，今晚这座球馆属于你。" :
                rankLetter == "A" ? "节奏已在线，再加两记连中就是传奇。" : "稳住起跳节奏，甜区就在指尖。";
            GUI.Label(new Rect(quoteRect.x + 10f * scale, quoteRect.y + 21f * scale, innerW - 16f * scale, 22f * scale), quoteText, quoteBodyStyle);
            y += 58f * scale;

            // Action Buttons
            for (int i = 0; i < buttons.Count; i++)
            {
                Rect br = new Rect(card.x + inset, y, innerW, btnRowH);
                if (AiBAGlassUiKit.DrawGlassButton(br, buttons[i].label, Mathf.RoundToInt(15f * scale), primary: i == 0))
                    buttons[i].action?.Invoke();
                y += btnRowH + btnGap;
            }
        }

        /// <summary>
        /// Draws the 1:1 Web Cover Menu layout over the live cover video (src/ui/menu.js schemeA):
        /// Brand Logo + Tagline + Featured Rack Rush Card + 3 Quick Mode Cards + Panoramic Bar + 7-Flagship Court & Player selectors.
        /// </summary>
        public static void DrawWebCoverMenu(
            Rect safeGui,
            float scale,
            GameModeKind activeMode,
            string courtLabel,
            string playerLabel,
            string recordText,
            Action<GameModeKind> onSelectAndStart,
            Action onOpenVenuePicker,
            Action onCyclePlayer)
        {
            // Left-to-right dark gradient scrim so cover video stays vivid while menu text pops
            FillRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.012f, 0.020f, 0.036f, 0.42f));

            float pad = 16f * scale;
            float w = Mathf.Min(safeGui.width - pad * 2f, 366f * scale);
            float x = safeGui.center.x - w * 0.5f;
            float y = safeGui.y + 58f * scale;

            // 1. Official Web Brand Logo (aiba-percent-battle-logo-v3.png)
            Texture2D logo = GetBrandLogo();
            if (logo != null)
            {
                float logoW = Mathf.Min(w * 0.72f, 250f * scale);
                float logoH = logoW * (425f / 768f);
                GUI.DrawTexture(new Rect(x, y, logoW, logoH), logo, ScaleMode.ScaleToFit);
                y += logoH + 6f * scale;
            }
            else
            {
                var brandStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(36f * scale),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Gold }
                };
                DrawShadowLabel(new Rect(x, y, w, 46f * scale), "aiBA · 百分大战", brandStyle, 3f * scale);
                y += 50f * scale;
            }

            // 2. Web Tagline
            var taglineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12.5f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.82f, 0.86f, 0.90f, 0.96f) }
            };
            DrawShadowLabel(new Rect(x, y, w, 22f * scale), "对着空气时出手，对着篮筐时杀手", taglineStyle, 1.5f * scale);
            y += 26f * scale;

            // 3. Featured Tile: 街机闯关 · 投篮机挑战 (RACK RUSH)
            Rect rushRect = new Rect(x, y, w, 96f * scale);
            DrawBorderedBox(rushRect, new Color(0.11f, 0.095f, 0.075f, 0.90f), new Color(0.79f, 0.64f, 0.42f, 0.95f), 2f * scale);
            FillRect(new Rect(rushRect.x + 12f * scale, rushRect.y + 2f, rushRect.width - 24f * scale, 2f), Gold);

            var eyebrowStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(11f * scale), fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.90f, 0.75f, 0.51f) } };
            var modeNameStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(23f * scale), fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.99f, 0.96f, 0.92f) } };
            var modeDescStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(10.5f * scale), normal = { textColor = new Color(0.84f, 0.80f, 0.76f) } };
            DrawShadowLabel(new Rect(rushRect.x + 14f * scale, rushRect.y + 10f * scale, w * 0.58f, 16f * scale), "街机闯关", eyebrowStyle, 1f * scale);
            DrawShadowLabel(new Rect(rushRect.x + 14f * scale, rushRect.y + 28f * scale, w * 0.58f, 30f * scale), "投篮机挑战", modeNameStyle, 2f * scale);
            GUI.Label(new Rect(rushRect.x + 14f * scale, rushRect.y + 62f * scale, w * 0.58f, 20f * scale), "连续供球，逐关达标", modeDescStyle);

            Rect rushBtn = new Rect(rushRect.xMax - 122f * scale, rushRect.y + 22f * scale, 110f * scale, 52f * scale);
            if (AiBAGlassUiKit.DrawGlassButton(rushBtn, "开始闯关 »", Mathf.RoundToInt(14f * scale), primary: true))
                onSelectAndStart?.Invoke(GameModeKind.RackRushClassic);
            y += 106f * scale;

            // 4. 3-Column Quick Modes: 百分大战 | 三分大赛 | 绝杀时刻
            float qGap = 8f * scale;
            float qW = (w - qGap * 2f) / 3f;
            float qH = 82f * scale;
            var quickItems = new (GameModeKind mode, string tag, string title, string sub, bool accent)[]
            {
                (GameModeKind.PercentBattle, "PERCENT", "百分大战", "先到 100", true),
                (GameModeKind.ThreePointContest, "CLASSIC", "三分大赛", "70 秒挑战", false),
                (GameModeKind.LastShot, "DAILY", "绝杀时刻", "每天一次", false)
            };
            var qTagStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(9f * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
            var qTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15.5f * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            var qSubStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(10f * scale), alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.76f, 0.82f, 0.88f) } };
            for (int i = 0; i < quickItems.Length; i++)
            {
                Rect qr = new Rect(x + i * (qW + qGap), y, qW, qH);
                Color border = quickItems[i].accent ? Gold : new Color(0.45f, 0.54f, 0.65f, 0.65f);
                DrawBorderedBox(qr, new Color(0.06f, 0.08f, 0.12f, 0.88f), border, 1.8f * scale);
                GUI.Label(new Rect(qr.x, qr.y + 10f * scale, qr.width, 14f * scale), quickItems[i].tag, qTagStyle);
                DrawShadowLabel(new Rect(qr.x, qr.y + 28f * scale, qr.width, 24f * scale), quickItems[i].title, qTitleStyle, 1.5f * scale);
                GUI.Label(new Rect(qr.x, qr.y + 56f * scale, qr.width, 16f * scale), quickItems[i].sub, qSubStyle);
                if (GUI.Button(qr, GUIContent.none, GUIStyle.none))
                    onSelectAndStart?.Invoke(quickItems[i].mode);
            }
            y += qH + 10f * scale;

            // 5. Full-width Panoramic Mode Bar + Free Practice
            float barH = 50f * scale;
            Rect panoRect = new Rect(x, y, w * 0.68f - 4f * scale, barH);
            DrawBorderedBox(panoRect, new Color(0.05f, 0.09f, 0.14f, 0.88f), new Color(0.44f, 0.85f, 1f, 0.65f), 1.5f * scale);
            var panoTag = new GUIStyle(qTagStyle) { alignment = TextAnchor.UpperLeft, normal = { textColor = HudCyan } };
            var panoTitle = new GUIStyle(qTitleStyle) { alignment = TextAnchor.LowerLeft, fontSize = Mathf.RoundToInt(14.5f * scale) };
            GUI.Label(new Rect(panoRect.x + 12f * scale, panoRect.y + 6f * scale, panoRect.width - 16f * scale, 14f * scale), "PANORAMIC · 云台环绕", panoTag);
            DrawShadowLabel(new Rect(panoRect.x + 12f * scale, panoRect.y + 22f * scale, panoRect.width - 16f * scale, 22f * scale), "全景投篮 · 自由走位", panoTitle, 1.5f * scale);
            if (GUI.Button(panoRect, GUIContent.none, GUIStyle.none))
                onSelectAndStart?.Invoke(GameModeKind.Panoramic);

            Rect pracRect = new Rect(panoRect.xMax + 8f * scale, y, w * 0.32f - 4f * scale, barH);
            DrawBorderedBox(pracRect, new Color(0.06f, 0.08f, 0.12f, 0.88f), new Color(0.49f, 0.99f, 0.42f, 0.55f), 1.5f * scale);
            DrawShadowLabel(pracRect, "自由练习", qTitleStyle, 1.5f * scale);
            if (GUI.Button(pracRect, GUIContent.none, GUIStyle.none))
                onSelectAndStart?.Invoke(GameModeKind.FreePractice);
            y += barH + 12f * scale;

            // 6. Flagship Venue Selector + Player Selector Row
            float selW = (w - 8f * scale) * 0.5f;
            float selH = 42f * scale;
            if (!string.IsNullOrEmpty(courtLabel))
            {
                if (AiBAGlassUiKit.DrawGlassButton(new Rect(x, y, selW, selH), courtLabel, Mathf.RoundToInt(12.5f * scale)))
                    onOpenVenuePicker?.Invoke();
            }
            if (!string.IsNullOrEmpty(playerLabel))
            {
                if (AiBAGlassUiKit.DrawGlassButton(new Rect(x + selW + 8f * scale, y, selW, selH), playerLabel, Mathf.RoundToInt(12.5f * scale)))
                    onCyclePlayer?.Invoke();
            }
            y += selH + 10f * scale;

            // 7. Credit / Record footer
            var footStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(10.5f * scale),
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.70f, 0.78f, 0.86f, 0.90f) }
            };
            DrawShadowLabel(new Rect(x, y, w, 20f * scale), $"aiBA PERCENT BATTLE · {recordText}", footStyle, 1f * scale);
        }

        /// <summary>
        /// Draws the 7-Flagship Venue Picker (NBA, Theater90s, Lunar, Tianshan, WalkingCastle, Rainforest, Christmas).
        /// </summary>
        public static void DrawFlagshipVenuePicker(
            Rect safeGui,
            float scale,
            VenuePresetManager venueManager,
            TrainingGymRackRushDriver liveDriver,
            Action onClose)
        {
            FillRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.04f, 0.72f));
            float w = Mathf.Min(safeGui.width - 24f * scale, 368f * scale);
            float h = Mathf.Min(safeGui.height - 64f * scale, 470f * scale);
            var card = new Rect(safeGui.center.x - w * 0.5f, safeGui.center.y - h * 0.5f, w, h);
            DrawBorderedBox(card, new Color(0.06f, 0.08f, 0.12f, 0.96f), Gold, 2f * scale);

            float inset = 14f * scale;
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(18f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Gold }
            };
            DrawShadowLabel(new Rect(card.x + inset, card.y + 10f * scale, w - inset * 2f - 70f * scale, 30f * scale),
                "选择主打球馆 (7 大球场)", titleStyle, 1.5f * scale);
            if (AiBAGlassUiKit.DrawGlassButton(new Rect(card.xMax - inset - 62f * scale, card.y + 10f * scale, 62f * scale, 30f * scale),
                "完成", Mathf.RoundToInt(13f * scale), primary: true))
            {
                onClose?.Invoke();
                return;
            }

            int cols = 2;
            float gap = 10f * scale;
            float gridTop = card.y + 50f * scale;
            float cellW = (w - inset * 2f - gap) / cols;
            float cellH = 88f * scale;

            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerCenter,
                padding = new RectOffset(4, 4, 2, 6),
                normal = { textColor = Color.white }
            };

            for (int i = 0; i < FlagshipSevenVenues.Length; i++)
            {
                VenuePresetKind kind = FlagshipSevenVenues[i];
                int r = i / cols;
                int c = i % cols;
                bool isLastFull = i == FlagshipSevenVenues.Length - 1 && FlagshipSevenVenues.Length % 2 == 1;
                float cw = isLastFull ? (w - inset * 2f) : cellW;
                var cell = new Rect(card.x + inset + (isLastFull ? 0f : c * (cellW + gap)), gridTop + r * (cellH + gap), cw, cellH);
                bool selected = venueManager.ActiveVenue == kind;
                if (selected)
                    FillRect(new Rect(cell.x - 2.5f, cell.y - 2.5f, cell.width + 5f, cell.height + 5f), Gold);

                GUI.DrawTexture(cell, AiBAGlassUiKit.GetVenueThumbnail(kind), ScaleMode.StretchToFill);
                FillRect(new Rect(cell.x, cell.yMax - 28f * scale, cell.width, 28f * scale), new Color(0f, 0f, 0f, 0.58f));
                DrawShadowLabel(cell, FlagshipVenueDisplayName(kind), labelStyle, 1.5f * scale);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                {
                    venueManager.ApplyVenue(kind);
                    if (liveDriver != null && liveDriver.Session != null)
                        liveDriver.Session.SetPhysicsProfile(venueManager.GetActivePhysicsProfile());
                    onClose?.Invoke();
                    return;
                }
            }
        }

        public static string LocalizeSpotLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "弧顶";
            if (AiBALocalization.Current != AiBALanguage.ZhCN) return raw;
            string low = raw.ToLowerInvariant();
            if (low.Contains("top")) return "弧顶";
            if (low.Contains("left corner")) return "左侧底角";
            if (low.Contains("right corner")) return "右侧底角";
            if (low.Contains("left wing") || low.Contains("left 45")) return "左侧 45°";
            if (low.Contains("right wing") || low.Contains("right 45")) return "右侧 45°";
            if (low.Contains("half") || low.Contains("logo") || low.Contains("mid")) return "中场 logo";
            return raw;
        }

        public static string FlagshipVenueDisplayName(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => "NBA 球馆",
            VenuePresetKind.Theater90s => "复古球馆",
            VenuePresetKind.LunarCrater => "月球陨石坑",
            VenuePresetKind.FlowerCourt => "天山鲜花球馆",
            VenuePresetKind.WalkingCastle => "哈尔的移动城堡",
            VenuePresetKind.Rainforest => "热带雨林球馆",
            VenuePresetKind.ChristmasEve => "圣诞球馆",
            _ => kind.ToString()
        };
    }
}
