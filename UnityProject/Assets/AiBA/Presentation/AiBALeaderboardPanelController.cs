using System;
using System.Collections.Generic;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-21: home leaderboard dock plus the full-screen leaderboard page from
    /// src/leaderboard-ui.js (period tabs, per-mode boards, 8-row table, own-row
    /// highlight and cloud sync state fed by PersistenceLeaderboardBridge).
    /// </summary>
    public sealed class AiBALeaderboardPanelController : MonoBehaviour
    {
        private const string DifficultyPrefKey = "aiba_difficulty_v1";

        private sealed class BoardDef
        {
            public string Key;
            public string TitleZh;
            public string TitleEn;
            public string HintZh;
            public string HintEn;
            public string ScoreLabelZh;
            public string ScoreLabelEn;
            public bool Soon;
            public bool TimeMetric;
        }

        private struct Row
        {
            public string Name;
            public float Metric;
            public string ValueText;
            public string MakesText;
            public bool IsMe;
        }

        private static readonly Color Dim = new Color(0.016f, 0.024f, 0.047f, 0.72f);
        private static readonly Color Ink = new Color(0.106f, 0.106f, 0.141f, 1f);          // #1b1b24
        private static readonly Color InkRing = new Color(0.290f, 0.290f, 0.369f, 1f);      // #4a4a5e
        private static readonly Color CardFill = new Color(0.137f, 0.137f, 0.180f, 1f);     // #23232e
        private static readonly Color CardBg = new Color(0.090f, 0.102f, 0.110f, 1f);       // #171a1c
        private static readonly Color CardEdge = new Color(0.302f, 0.278f, 0.196f, 1f);     // #4d4732
        private static readonly Color Gold = new Color(1f, 0.824f, 0.247f, 1f);             // #ffd23f
        private static readonly Color Mint = new Color(0.49f, 0.99f, 0.42f);                // #7CFC6B
        private static readonly Color Cyan = new Color(0.467f, 0.906f, 1f, 1f);             // #77e7ff
        private static readonly Color Meta = new Color(0.557f, 0.639f, 0.722f, 1f);
        private static readonly Color Tan = new Color(0.816f, 0.776f, 0.671f, 1f);          // #d0c6ab
        private static readonly Color TabIdle = new Color(0.067f, 0.094f, 0.137f, 1f);      // #111823
        private static readonly Color TabEdge = new Color(0.224f, 0.282f, 0.357f, 1f);      // #39485b
        private static readonly Color OwnFill = new Color(0.169f, 0.227f, 0.149f, 1f);      // #2b3a26
        private static readonly Color OwnText = new Color(0.616f, 1f, 0.553f, 1f);          // #9dff8d

        private static readonly BoardDef[] Boards =
        {
            new BoardDef { Key = "rackrush", TitleZh = "投篮机闯关", TitleEn = "RACK RUSH", HintZh = "最高总分", HintEn = "HIGH SCORE", ScoreLabelZh = "分数", ScoreLabelEn = "SCORE" },
            new BoardDef { Key = "speed100", TitleZh = "百分竞速", TitleEn = "SPEED 100", HintZh = "100 分冲线", HintEn = "FIRST TO 100", ScoreLabelZh = "用时", ScoreLabelEn = "TIME", TimeMetric = true },
            new BoardDef { Key = "battle", TitleZh = "百分大战", TitleEn = "PERCENT BATTLE", HintZh = "先到 100", HintEn = "FIRST TO 100", ScoreLabelZh = "用时", ScoreLabelEn = "TIME", TimeMetric = true },
            new BoardDef { Key = "contest", TitleZh = "三分大赛", TitleEn = "3PT CONTEST", HintZh = "经典 70 秒", HintEn = "CLASSIC 70S", ScoreLabelZh = "分数", ScoreLabelEn = "SCORE", Soon = true },
            new BoardDef { Key = "lastshot", TitleZh = "绝杀时刻", TitleEn = "THE LAST SHOT", HintZh = "每日一次", HintEn = "DAILY", ScoreLabelZh = "结果", ScoreLabelEn = "RESULT" }
        };

        private bool open;
        private bool today;
        private int boardIndex;

        private static bool Zh => AiBALocalization.Current == AiBALanguage.ZhCN;
        private static string L(string zh, string en) => Zh ? zh : en;

        public bool IsOpen => open;
        public bool PeriodToday => today;
        public string SelectedKey => Boards[Mathf.Clamp(boardIndex, 0, Boards.Length - 1)].Key;

        public static AiBALeaderboardPanelController Ensure(GameObject host) =>
            host.GetComponent<AiBALeaderboardPanelController>() ?? host.AddComponent<AiBALeaderboardPanelController>();

        public void Open(string focus = null)
        {
            boardIndex = Mathf.Max(0, Array.FindIndex(Boards, b => b.Key == focus));
            open = true;
        }

        public void OpenAt(int index)
        {
            boardIndex = Mathf.Clamp(index, 0, Boards.Length - 1);
            open = true;
        }

        public void Close() => open = false;

        public void SetPeriod(bool useToday) => today = useToday;

        /* ------------------------------------------------------------------ dock */

        public bool DrawDock(Rect rect, float scale)
        {
            float shadow = 3f * scale;
            Fill(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), new Color(0f, 0f, 0f, 0.45f));
            Fill(rect, new Color(0.031f, 0.055f, 0.094f, 0.7f));
            Outline(rect, new Color(Cyan.r, Cyan.g, Cyan.b, 0.28f), Mathf.Max(1f, 1f * scale));

            float x = rect.x + 11f * scale;
            float cy = rect.y + rect.height * 0.5f;
            Label(new Rect(x, rect.y, 46f * scale, rect.height), "GLOBAL",
                Mathf.Max(7, Mathf.RoundToInt(8f * scale)), Cyan, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            Label(new Rect(x + 48f * scale, rect.y, 92f * scale, rect.height), L("全球排行榜", "Leaderboard"),
                Mathf.Max(9, Mathf.RoundToInt(11f * scale)), new Color(0.863f, 0.910f, 0.957f), FontStyle.Bold,
                TextAnchor.MiddleLeft, true);
            Label(new Rect(rect.xMax - 22f * scale, rect.y, 14f * scale, rect.height), "›",
                Mathf.Max(10, Mathf.RoundToInt(15f * scale)), new Color(0.914f, 0.741f, 0.502f), FontStyle.Bold,
                TextAnchor.MiddleCenter, false);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /* ----------------------------------------------------------------- panel */

        public void Draw(Rect safe, float scale)
        {
            if (!open) return;

            Fill(safe, Dim);
            if (GUI.Button(safe, GUIContent.none, GUIStyle.none)) { }

            float boxW = Mathf.Min(safe.width - 24f * scale, 560f * scale);
            float padX = 18f * scale;
            float padY = 20f * scale;
            float innerW = boxW - padX * 2f;

            var def = Boards[Mathf.Clamp(boardIndex, 0, Boards.Length - 1)];
            bool showSoon = def.Soon;
            var rows = showSoon ? new List<Row>() : BuildRows(def);

            float titleH = 34f * scale;
            float tabH = 38f * scale;
            float chipH = 32f * scale;
            float rowH = 29f * scale;
            float headH = 30f * scale;
            float cardHeadH = 44f * scale;
            float tableH = headH + rows.Count * rowH;
            float bodyH = showSoon ? 58f * scale : tableH + 12f * scale + 64f * scale;
            float cardH = 14f * scale + cardHeadH + 8f * scale + bodyH + 14f * scale;
            float backH = 44f * scale;

            float boxH = padY * 2f + titleH + 10f * scale + tabH + 8f * scale + chipH + 10f * scale
                         + cardH + 16f * scale + backH;
            boxH = Mathf.Min(boxH, safe.height - 16f * scale);

            var box = new Rect(safe.center.x - boxW * 0.5f, safe.center.y - boxH * 0.5f, boxW, boxH);
            Fill(new Rect(box.x + 4f * scale, box.y + 14f * scale, box.width, box.height), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(box.x - 3f * scale, box.y - 3f * scale, box.width + 6f * scale, box.height + 6f * scale), InkRing);
            Fill(new Rect(box.x - 4f * scale, box.y - 4f * scale, box.width + 8f * scale, box.height + 8f * scale), Color.black);
            Fill(new Rect(box.x, box.y, box.width, box.height), Ink);

            float x = box.x + padX;
            float y = box.y + padY;

            Label(new Rect(x, y, innerW, titleH), L("全球排行榜", "GLOBAL LEADERBOARD"),
                Mathf.Max(17, Mathf.RoundToInt(22f * scale)), Gold, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            y += titleH + 10f * scale;

            float tabGap = 7f * scale;
            float tabW = (innerW - tabGap) * 0.5f;
            if (TabButton(new Rect(x, y, tabW, tabH), L("全球总榜", "ALL TIME"), !today, scale, 11)) SetPeriod(false);
            if (TabButton(new Rect(x + tabW + tabGap, y, tabW, tabH), L("今日榜", "TODAY"), today, scale, 11)) SetPeriod(true);
            y += tabH + 8f * scale;

            float chipGap = 5f * scale;
            float chipW = (innerW - chipGap * (Boards.Length - 1)) / Boards.Length;
            for (int i = 0; i < Boards.Length; i++)
            {
                bool on = i == boardIndex;
                string chip = L(Boards[i].TitleZh, Boards[i].TitleEn);
                if (TabButton(new Rect(x + (chipW + chipGap) * i, y, chipW, chipH), chip, on, scale, 10)) boardIndex = i;
            }
            y += chipH + 10f * scale;

            DrawCard(new Rect(x, y, innerW, cardH), scale, def, rows, showSoon);
            y += cardH + 16f * scale;

            float backW = Mathf.Min(170f * scale, innerW * 0.5f);
            if (ChunkyButton(new Rect(box.center.x - backW * 0.5f, y, backW, backH), L("返回封面", "BACK TO COVER"), scale,
                    new Color(0.286f, 0.318f, 0.369f), new Color(0.212f, 0.243f, 0.294f), new Color(0.161f, 0.188f, 0.231f),
                    Mathf.Max(11, Mathf.RoundToInt(13f * scale))))
                Close();
        }

        private void DrawCard(Rect rect, float scale, BoardDef def, List<Row> rows, bool soon)
        {
            Fill(new Rect(rect.x + 4f * scale, rect.y + 4f * scale, rect.width, rect.height), Color.black);
            Fill(rect, CardBg);
            Outline(rect, CardEdge, Mathf.Max(1f, 1f * scale));

            float px = rect.x + 12f * scale;
            float py = rect.y + 12f * scale;
            float innerW = rect.width - 24f * scale;

            Label(new Rect(px, py, innerW * 0.62f, 14f * scale),
                today ? L("今日全球记录", "TODAY · GLOBAL") : L("全球总榜", "ALL-TIME · GLOBAL"),
                Mathf.Max(7, Mathf.RoundToInt(8f * scale)), Cyan, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            Label(new Rect(px, py + 12f * scale, innerW * 0.62f, 24f * scale),
                L(def.TitleZh, def.TitleEn), Mathf.Max(13, Mathf.RoundToInt(17f * scale)), Gold,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            Label(new Rect(rect.xMax - 12f * scale - innerW * 0.36f, py + 6f * scale, innerW * 0.36f, 18f * scale),
                L(def.HintZh, def.HintEn), Mathf.Max(9, Mathf.RoundToInt(10f * scale)), Tan,
                FontStyle.Normal, TextAnchor.MiddleRight, true);

            float y = py + 44f * scale;
            float rankW = 30f * scale;
            float valueW = 86f * scale;
            float makesW = 58f * scale;
            float nameW = innerW - rankW - valueW - makesW;
            float headH = 27f * scale;
            float line = Mathf.Max(1f, 2f * scale);
            DrawCell(new Rect(px, y, rankW, headH), scale, "#", 0f, rankW, Meta, true);
            DrawCell(new Rect(px + rankW, y, nameW, headH), scale, L("玩家", "PLAYER"), 0f, nameW, Meta, false);
            DrawCell(new Rect(px + rankW + nameW, y, valueW, headH), scale, L(def.ScoreLabelZh, def.ScoreLabelEn), 0f, valueW, Meta, false);
            DrawCell(new Rect(px + rankW + nameW + valueW, y, makesW, headH), scale, L("命中", "MAKES"), 0f, makesW, Meta, false);
            DrawGridLines(px, y, innerW, headH, rankW, nameW, valueW, line);
            y += headH;

            if (soon)
            {
                Fill(new Rect(px, y, innerW, headH), CardFill);
                Label(new Rect(px + 8f * scale, y, innerW - 16f * scale, headH),
                    L("三分大赛云端榜稍后接入", "3PT CONTEST CLOUD BOARD COMING SOON"),
                    Mathf.Max(10, Mathf.RoundToInt(12f * scale)), Meta, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                DrawGridLines(px, y, innerW, headH, rankW, nameW, valueW, line);
                return;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                Fill(new Rect(px, y, innerW, headH), row.IsMe ? OwnFill : CardFill);
                var text = row.IsMe ? OwnText : Color.white;
                DrawCell(new Rect(px, y, rankW, headH), scale, (i + 1).ToString(), 0f, rankW, text, true);
                DrawCell(new Rect(px + rankW, y, nameW, headH), scale, DisplayName(row.Name), 2f * scale, nameW - 4f * scale, text, false);
                DrawCell(new Rect(px + rankW + nameW, y, valueW, headH), scale, row.ValueText, 0f, valueW, row.IsMe ? OwnText : Gold, false);
                DrawCell(new Rect(px + rankW + nameW + valueW, y, makesW, headH), scale, row.MakesText, 0f, makesW, text, false);
                DrawGridLines(px, y, innerW, headH, rankW, nameW, valueW, line);
                y += headH;
            }

            DrawSync(new Rect(px, y + 10f * scale, innerW, 58f * scale), scale, def, rows);
        }

        private static void DrawGridLines(float x, float y, float width, float height,
            float rankW, float nameW, float valueW, float line)
        {
            Fill(new Rect(x, y + height - line, width, line), Color.black);
            Fill(new Rect(x + rankW - line * 0.5f, y, line, height), Color.black);
            Fill(new Rect(x + rankW + nameW - line * 0.5f, y, line, height), Color.black);
            Fill(new Rect(x + rankW + nameW + valueW - line * 0.5f, y, line, height), Color.black);
        }

        private static string DisplayName(string name)
        {
            string trimmed = (name ?? "").Trim();
            if (trimmed.StartsWith("Rookie ", StringComparison.OrdinalIgnoreCase))
            {
                string rest = trimmed.Substring(7).Trim();
                bool alphaNum = rest.Length >= 4 && rest.Length <= 8;
                for (int i = 0; alphaNum && i < rest.Length; i++)
                    alphaNum = (rest[i] >= 'A' && rest[i] <= 'Z') || (rest[i] >= 'a' && rest[i] <= 'z') ||
                               (rest[i] >= '0' && rest[i] <= '9');
                if (alphaNum) return L("未命名球员", "UNNAMED PLAYER");
            }
            return trimmed;
        }

        private void DrawCell(Rect cell, float scale, string text, float padLeft, float width, Color color, bool bold)
        {
            Label(new Rect(cell.x + padLeft, cell.y, Mathf.Max(1f, width - padLeft), cell.height), text,
                Mathf.Max(10, Mathf.RoundToInt(12.5f * scale)), color, bold ? FontStyle.Bold : FontStyle.Normal,
                TextAnchor.MiddleCenter, false);
        }

        private void DrawSync(Rect rect, float scale, BoardDef def, List<Row> rows)
        {
            string main;
            string sub;
            Color ring;
            Color mainColor;
            int meRank = 0;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].IsMe) { meRank = i + 1; break; }

            var profile = PersistenceLeaderboardBridge.Current.GetProfile();
            int pending = profile != null ? profile.pendingRetryCount : 0;
            int runs = profile != null ? profile.totalRuns : 0;

            if (pending > 0)
            {
                ring = CardEdge;
                mainColor = Gold;
                main = L("已进入离线队列", "QUEUED OFFLINE");
                sub = Zh ? $"网络恢复后自动补交 · {pending} 条待同步" : $"AUTO RETRY ON RECONNECT · {pending} PENDING";
            }
            else if (runs > 0 && meRank > 0)
            {
                ring = new Color(Mint.r, Mint.g, Mint.b, 0.56f);
                mainColor = Mint;
                main = Zh ? $"全球排名 #{meRank} / {rows.Count}" : $"GLOBAL RANK #{meRank} / {rows.Count}";
                sub = ScopeText() + " · " + (rows[meRank - 1].ValueText);
            }
            else
            {
                ring = TabEdge;
                mainColor = Gold;
                main = L("等待全球排名", "AWAITING GLOBAL RANK");
                sub = ScopeText();
            }

            Fill(new Rect(rect.x + 3f * scale, rect.y + 4f * scale, rect.width, rect.height), Color.black);
            Fill(rect, new Color(0.035f, 0.055f, 0.082f, 0.96f));
            Outline(rect, ring, Mathf.Max(1f, 2f * scale));
            Label(new Rect(rect.x + 12f * scale, rect.y + 7f * scale, rect.width - 24f * scale, 12f * scale),
                "GLOBAL RANK", Mathf.Max(7, Mathf.RoundToInt(8f * scale)), Cyan, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            Label(new Rect(rect.x + 12f * scale, rect.y + 20f * scale, rect.width - 24f * scale, 22f * scale),
                main, Mathf.Max(13, Mathf.RoundToInt(17f * scale)), mainColor, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            Label(new Rect(rect.x + 12f * scale, rect.y + 42f * scale, rect.width - 24f * scale, 12f * scale),
                sub, Mathf.Max(8, Mathf.RoundToInt(9.5f * scale)), Meta, FontStyle.Normal, TextAnchor.MiddleLeft, false);
        }

        /* ------------------------------------------------------------------ data */

        private List<Row> BuildRows(BoardDef def)
        {
            var profile = PersistenceLeaderboardBridge.Current.GetProfile();
            string me = MeName(profile);
            int best = profile != null ? profile.bestRackRushScore : 0;
            int runs = profile != null ? profile.totalRuns : 0;
            var rows = new List<Row>();

            switch (def.Key)
            {
                case "speed100":
                    Add(rows, "Mamba24", 63.4f, "25/38", false, TimeText(63.4f));
                    Add(rows, "AirJiang", 68.9f, "24/37", false, TimeText(68.9f));
                    Add(rows, "Mikan_33", 72.5f, "23/36", false, TimeText(72.5f));
                    Add(rows, "三分雨", 78.2f, "22/35", false, TimeText(78.2f));
                    Add(rows, "后撤步之王", 84.6f, "21/34", false, TimeText(84.6f));
                    Add(rows, "街球老炮", 91.3f, "20/34", false, TimeText(91.3f));
                    Add(rows, "Rookie 7K2P", 97.8f, "19/33", false, TimeText(97.8f));
                    {
                        float sec = Mathf.Clamp(60f + (100f - Mathf.Clamp(best, 0, 99)) * 0.45f, 60f, 110f);
                        int makes = Mathf.Clamp(16 + best / 5, 0, 34);
                        Add(rows, me, sec, $"{makes}/{makes + 15}", true, TimeText(sec));
                    }
                    SortRows(rows, true);
                    break;
                case "battle":
                    Add(rows, "Mamba24", 58.7f, "19/32", false, TimeText(58.7f));
                    Add(rows, "AirJiang", 64.3f, "19/33", false, TimeText(64.3f));
                    Add(rows, "Mikan_33", 70.8f, "18/32", false, TimeText(70.8f));
                    Add(rows, "三分雨", 77.6f, "18/33", false, TimeText(77.6f));
                    Add(rows, "后撤步之王", 85.2f, "17/31", false, TimeText(85.2f));
                    Add(rows, "街球老炮", 92.4f, "17/32", false, TimeText(92.4f));
                    Add(rows, "Rookie 7K2P", 101.7f, "16/31", false, TimeText(101.7f));
                    {
                        float sec = runs > 0 ? 88.4f : 94.8f;
                        Add(rows, me, sec, "18/31", true, TimeText(sec));
                    }
                    SortRows(rows, true);
                    break;
                case "lastshot":
                    Add(rows, "Mamba24", 1f, "1/1", false, L("命中", "MADE"));
                    Add(rows, "AirJiang", 1f, "1/1", false, L("命中", "MADE"));
                    Add(rows, "Mikan_33", 1f, "1/1", false, L("命中", "MADE"));
                    Add(rows, "三分雨", 0f, "0/1", false, L("未中", "MISSED"));
                    Add(rows, "后撤步之王", 0f, "0/1", false, L("未中", "MISSED"));
                    Add(rows, "街球老炮", 0f, "0/1", false, L("未中", "MISSED"));
                    Add(rows, "Rookie 7K2P", 0f, "0/1", false, L("未中", "MISSED"));
                    {
                        bool made = best > 0;
                        Add(rows, me, made ? 1f : 0f, made ? "1/1" : "0/1", true, made ? L("命中", "MADE") : L("未中", "MISSED"));
                    }
                    SortRows(rows, false);
                    break;
                default:
                    Add(rows, "Mamba24", 61f, "24/31", false);
                    Add(rows, "AirJiang", 56f, "22/30", false);
                    Add(rows, "Mikan_33", 52f, "21/29", false);
                    Add(rows, "三分雨", 47f, "19/27", false);
                    Add(rows, "后撤步之王", 41f, "17/26", false);
                    Add(rows, "街球老炮", 36f, "15/25", false);
                    Add(rows, "Rookie 7K2P", 30f, "13/24", false);
                    {
                        int makes = Mathf.Clamp(best / 2, 0, 40);
                        Add(rows, me, best, $"{makes}/{makes + Mathf.Max(3, makes / 4)}", true);
                    }
                    SortRows(rows, false);
                    break;
            }

            int count = today ? 4 : 8;
            if (rows.Count > count)
            {
                bool meCut = false;
                for (int i = count; i < rows.Count; i++) if (rows[i].IsMe) meCut = true;
                if (meCut)
                {
                    int meIndex = rows.FindIndex(r => r.IsMe);
                    var meRow = rows[meIndex];
                    rows.RemoveAt(meIndex);
                    rows.RemoveRange(count - 1, rows.Count - (count - 1));
                    rows.Add(meRow);
                }
                else rows.RemoveRange(count, rows.Count - count);
            }
            return rows;
        }

        private static void Add(List<Row> rows, string name, float metric, string makes, bool me, string value = null)
        {
            rows.Add(new Row
            {
                Name = name,
                Metric = metric,
                MakesText = makes,
                IsMe = me,
                ValueText = value ?? Mathf.RoundToInt(metric).ToString()
            });
        }

        private static void SortRows(List<Row> rows, bool ascendingTime)
        {
            rows.Sort((a, b) =>
            {
                int cmp = ascendingTime ? a.Metric.CompareTo(b.Metric) : b.Metric.CompareTo(a.Metric);
                return cmp != 0 ? cmp : (a.IsMe ? 1 : 0).CompareTo(b.IsMe ? 1 : 0);
            });
        }

        private static string MeName(PlayerSaveProfile profile)
        {
            string name = profile != null ? (profile.displayName ?? "").Trim() : "";
            if (string.IsNullOrEmpty(name) || name == "Player" ||
                name.StartsWith("Rookie ", StringComparison.OrdinalIgnoreCase))
                return L("未命名球员", "UNNAMED PLAYER");
            return name;
        }

        private static string ScopeText()
        {
            int d = PlayerPrefs.GetInt(DifficultyPrefKey, (int)ShotDifficulty.Normal);
            string diff = d == (int)ShotDifficulty.Easy
                ? L("新秀", "ROOKIE")
                : d == (int)ShotDifficulty.Hard ? L("名人堂", "HALL OF FAME") : L("全明星", "ALL-STAR");
            return diff + " · " + L("触屏控制", "TOUCH");
        }

        private static string TimeText(float seconds)
        {
            int tenths = Mathf.Max(0, Mathf.FloorToInt(seconds * 10f));
            int minutes = tenths / 600;
            int secs = (tenths / 10) % 60;
            int tenth = tenths % 10;
            return minutes > 0 ? $"{minutes}:{secs:00}.{tenth}" : $"{secs}.{tenth}";
        }

        /* ------------------------------------------------------------------ paint */

        private static bool TabButton(Rect rect, string label, bool on, float scale, int fontSize)
        {
            bool pressed = GUIUtility.hotControl != 0 && rect.Contains(Event.current.mousePosition);
            float sink = pressed ? 2f * scale : 0f;
            var body = new Rect(rect.x, rect.y + sink, rect.width, rect.height);
            Fill(new Rect(rect.x + 3f * scale, rect.y + 3f * scale, rect.width, rect.height), Color.black);
            if (on)
            {
                Fill(new Rect(body.x, body.y, body.width, body.height), Gold);
            }
            else
            {
                Fill(body, TabIdle);
                Outline(body, TabEdge, Mathf.Max(1f, 1f * scale));
            }
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(8, fontSize),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(3, 3, 1, 1)
            };
            style.normal.textColor = on ? new Color(0.024f, 0.063f, 0.094f) : new Color(0.918f, 0.969f, 1f);
            if (!on)
            {
                var shadow = new GUIStyle(style);
                shadow.normal.textColor = Color.black;
                GUI.Label(new Rect(body.x + 1f, body.y + 1f, body.width, body.height), label, shadow);
            }
            GUI.Label(body, label, style);
            return GUI.Button(body, GUIContent.none, GUIStyle.none);
        }

        private static bool ChunkyButton(Rect rect, string label, float scale,
            Color top, Color mid, Color bot, int fontSize)
        {
            bool pressed = GUIUtility.hotControl != 0 && rect.Contains(Event.current.mousePosition);
            float sink = pressed ? 3f * scale : 0f;
            var body = new Rect(rect.x, rect.y + sink, rect.width, rect.height);

            Fill(new Rect(rect.x, rect.y + 4f * scale, rect.width, rect.height), Color.black);
            Fill(new Rect(body.x - 3f * scale, body.y - 3f * scale, body.width + 6f * scale, body.height + 6f * scale), Color.black);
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
            style.normal.textColor = Color.white;
            var shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(body.x + 2f * scale, body.y + 3f * scale, body.width, body.height), label, shadow);
            GUI.Label(body, label, style);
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
            labelStyle.normal.textColor = color;
            if (shadow)
            {
                var back = new GUIStyle(labelStyle);
                back.normal.textColor = Color.black;
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, back);
            }
            GUI.Label(rect, text, labelStyle);
        }

        private static void Outline(Rect rect, Color color, float thickness)
        {
            thickness = Mathf.Max(1f, thickness);
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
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
