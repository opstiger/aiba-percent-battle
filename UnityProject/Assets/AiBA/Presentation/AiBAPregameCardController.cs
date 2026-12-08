using System;
using System.Collections.Generic;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-18 pre-game matchup cards: 1:1 port of frozen web src/opponent-select.js (dock, picker,
    /// aiba_opponents_v1 persistence) and src/ui/pregame.js (battle VS card with metric bars,
    /// contest "对位介绍" lineup with random draw order).
    /// </summary>
    public sealed class AiBAPregameCardController : MonoBehaviour
    {
        public const string PrefKey = "aiba_opponents_v1";
        public const string DifficultyPrefKey = "aiba_difficulty_v1";

        private const int FirstToScore = 100;
        private const int MeterVisibleShots = 5;
        private const int ContestSlots = 3;
        private const int BattleSlots = 1;

        [Serializable]
        private class OpponentPrefs
        {
            public string[] contest;
            public string[] battle;
        }

        private enum Screen { Closed, Picker, BattleIntro, ContestIntro }

        private static readonly Color Gold = new Color(1f, 0.78f, 0.26f);
        private static readonly Color Mint = new Color(0.49f, 0.99f, 0.42f);
        private static readonly Color Cyan = new Color(0.47f, 0.9f, 1f);
        private static readonly Color Coral = new Color(1f, 0.62f, 0.55f);
        private static readonly Color Paper = new Color(0.93f, 0.97f, 1f);

        private static readonly string[] TalkZh =
        {
            "三分线外是我的地盘。", "今晚我让你两个花球。", "方块小子,回家再练十年。",
            "我闭着眼都比你准。", "听到观众在喊谁的名字了吗?", "希望你的手别抖。"
        };

        private static readonly string[] TalkEn =
        {
            "Beyond the arc is my turf.", "I'll spot you two money balls tonight.",
            "Go home and train ten more years, block boy.", "I shoot better with my eyes closed.",
            "Hear the crowd chanting my name?", "Hope your hands don't shake."
        };

        private static readonly List<LegendRosterSpec> PoolCache = BuildPool();

        private Screen screen;
        private GameModeKind mode = GameModeKind.PercentBattle;
        private LegendRosterSpec me;
        private Action onBack;
        private Action onStart;
        private Action onPractice;
        private readonly List<string> pending = new List<string>();
        private readonly List<LegendRosterSpec> opponents = new List<LegendRosterSpec>();
        private readonly List<string> opponentTalkZh = new List<string>();
        private readonly List<string> opponentTalkEn = new List<string>();
        private readonly List<LegendRosterSpec> lineup = new List<LegendRosterSpec>();
        private Vector2 gridScroll;
        private Vector2 introScroll;
        private string status;
        private float statusUntil;
        private bool rulesOpen;
        private string talkZh;
        private string talkEn;

        public bool IsOpen => screen != Screen.Closed;
        public GameModeKind Mode => mode;
        public IReadOnlyList<LegendRosterSpec> Opponents => opponents;

        public static AiBAPregameCardController Ensure(GameObject host) =>
            host.GetComponent<AiBAPregameCardController>() ?? host.AddComponent<AiBAPregameCardController>();

        public bool Supports(GameModeKind kind) =>
            kind == GameModeKind.PercentBattle || kind == GameModeKind.ThreePointContest;

        public void OpenPicker(GameModeKind kind, LegendRosterSpec mySpec, Action back)
        {
            mode = kind;
            me = mySpec;
            onBack = back;
            pending.Clear();
            foreach (var id in Saved(kind))
                if (!SameId(id, mySpec.Id) && pending.Count < MaxSlots(kind))
                    pending.Add(id);
            screen = Screen.Picker;
            gridScroll = Vector2.zero;
            status = null;
        }

        public void OpenIntro(GameModeKind kind, LegendRosterSpec mySpec, Action start, Action practice)
        {
            mode = kind;
            me = mySpec;
            onStart = start;
            onPractice = practice;
            RollOpponents();
            screen = kind == GameModeKind.PercentBattle ? Screen.BattleIntro : Screen.ContestIntro;
            introScroll = Vector2.zero;
            rulesOpen = false;
        }

        public void Close()
        {
            screen = Screen.Closed;
            onBack = null;
            onStart = null;
            onPractice = null;
        }

        public void TogglePick(string id)
        {
            if (string.IsNullOrEmpty(id) || SameId(id, me.Id)) return;
            int max = MaxSlots(mode);
            int index = pending.IndexOf(id);
            if (index >= 0)
            {
                pending.RemoveAt(index);
            }
            else if (max == 1)
            {
                pending.Clear();
                pending.Add(id);
            }
            else if (pending.Count < max)
            {
                pending.Add(id);
            }
            else
            {
                status = L("最多指定 3 名对手", "Up to 3 rivals");
                statusUntil = Time.unscaledTime + 2f;
                return;
            }
        }

        public void ClearPicks()
        {
            pending.Clear();
            status = null;
        }

        public void ConfirmPicks()
        {
            var prefs = LoadPrefs();
            string[] ids = pending.Count > 0 ? pending.ToArray() : null;
            if (mode == GameModeKind.PercentBattle) prefs.battle = ids;
            else prefs.contest = ids;
            SavePrefs(prefs);
            status = L(pending.Count > 0 ? "对手已锁定" : "已切回随机对手",
                pending.Count > 0 ? "Rivals locked" : "Back to random rivals");
            statusUntil = Time.unscaledTime + 1.4f;
            Close();
        }

        public List<string> Saved(GameModeKind kind)
        {
            var prefs = LoadPrefs();
            var raw = kind == GameModeKind.PercentBattle ? prefs.battle : prefs.contest;
            var result = new List<string>();
            if (raw == null) return result;
            foreach (var id in raw)
            {
                if (string.IsNullOrEmpty(id) || result.Contains(id)) continue;
                if (!LegendRosterCatalog.TryGet(id, out _)) continue;
                if (result.Count >= MaxSlots(kind)) break;
                result.Add(id);
            }
            return result;
        }

        private static OpponentPrefs LoadPrefs()
        {
            string raw = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return new OpponentPrefs();
            try
            {
                return JsonUtility.FromJson<OpponentPrefs>(raw) ?? new OpponentPrefs();
            }
            catch (Exception)
            {
                return new OpponentPrefs();
            }
        }

        private static void SavePrefs(OpponentPrefs prefs)
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(prefs));
            PlayerPrefs.Save();
        }

        private static int MaxSlots(GameModeKind kind) =>
            kind == GameModeKind.PercentBattle ? BattleSlots : ContestSlots;

        private static bool SameId(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static List<LegendRosterSpec> BuildPool()
        {
            var list = new List<LegendRosterSpec>();
            list.AddRange(LegendRosterCatalog.ClassicProcedural17);
            list.AddRange(LegendRosterCatalog.CoverStars5);
            return list;
        }

        private void RollOpponents()
        {
            var picks = new List<LegendRosterSpec>();
            foreach (var id in Saved(mode))
            {
                if (SameId(id, me.Id)) continue;
                if (LegendRosterCatalog.TryGet(id, out var spec)) picks.Add(spec);
            }

            var rest = new List<LegendRosterSpec>();
            foreach (var star in PoolCache)
            {
                if (SameId(star.Id, me.Id)) continue;
                bool chosen = false;
                foreach (var pick in picks) chosen |= SameId(pick.Id, star.Id);
                if (!chosen) rest.Add(star);
            }
            Shuffle(rest);

            opponents.Clear();
            if (mode == GameModeKind.PercentBattle)
            {
                if (picks.Count > 0) opponents.Add(picks[0]);
                else if (rest.Count > 0) opponents.Add(rest[0]);
            }
            else
            {
                int count = Mathf.Max(UnityEngine.Random.value < 0.5f ? 2 : 3, picks.Count);
                opponents.AddRange(picks);
                foreach (var star in rest)
                {
                    if (opponents.Count >= count) break;
                    opponents.Add(star);
                }
            }

            int talkIndex = UnityEngine.Random.Range(0, TalkZh.Length);
            talkZh = TalkZh[talkIndex];
            talkEn = TalkEn[talkIndex];

            opponentTalkZh.Clear();
            opponentTalkEn.Clear();
            foreach (var star in opponents)
            {
                int index = UnityEngine.Random.Range(0, TalkZh.Length);
                opponentTalkZh.Add(TalkZh[index]);
                opponentTalkEn.Add(TalkEn[index]);
            }

            lineup.Clear();
            lineup.Add(me);
            lineup.AddRange(opponents);
            Shuffle(lineup);
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private static string L(string zh, string en) =>
            AiBALocalization.Current == AiBALanguage.ZhCN ? zh : en;

        private static GUIStyle Label(float scale, Color color, FontStyle style = FontStyle.Normal,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false, bool rich = false)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * scale),
                fontStyle = style,
                alignment = anchor,
                wordWrap = wrap,
                richText = rich,
                normal = { textColor = color }
            };
        }

        private static bool Button(Rect rect, string label, float scale, bool primary = false, bool active = false)
        {
            return AiBAGlassUiKit.DrawGlassButton(rect, label, Mathf.RoundToInt(14f * scale),
                primary: primary, active: active);
        }

        private static void Accent(Rect rect, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private static void Border(Rect rect, Color color, float thickness)
        {
            Accent(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Accent(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Accent(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Accent(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static Color Hex(uint rgb, Color fallback)
        {
            if (rgb == 0) return fallback;
            return new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);
        }

        private static string Stars(int rating)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(rating / 20f), 0, 5);
            return new string('★', filled).PadRight(5, '☆');
        }

        private static int MetricValue(double value) =>
            Mathf.Clamp(Mathf.RoundToInt((float)value), 12, 99);

        private static int DifficultyPref() => PlayerPrefs.GetInt(DifficultyPrefKey, 0);

        // ---------------- difficulty page dock ----------------

        public void DrawDock(Rect rect, float scale, GameModeKind kind, LegendRosterSpec mySpec)
        {
            if (!Supports(kind)) return;
            AiBAGlassUiKit.DrawGlassPanel(rect);
            var names = new List<string>();
            foreach (var id in Saved(kind))
            {
                if (SameId(id, mySpec.Id)) continue;
                if (LegendRosterCatalog.TryGet(id, out var spec)) names.Add(spec.DisplayName);
            }
            int max = MaxSlots(kind);
            Accent(new Rect(rect.x, rect.y + 10f * scale, 4f * scale, rect.height - 20f * scale),
                new Color(1f, 0.42f, 0.29f, 0.9f));
            var badge = new Rect(rect.x + 12f * scale, rect.y + 14f * scale, 46f * scale, 38f * scale);
            Accent(badge, new Color(1f, 0.42f, 0.29f, 0.92f));
            GUI.Label(badge, names.Count > 0 ? "VS" : "RND",
                Label(scale * 0.82f, new Color(0.09f, 0.03f, 0.02f), FontStyle.Bold, TextAnchor.MiddleCenter));

            GUI.Label(new Rect(rect.x + 66f * scale, rect.y + 8f * scale, rect.width - 150f * scale, 16f * scale),
                "OPPONENTS", Label(scale * 0.62f, Coral, FontStyle.Bold));
            GUI.Label(new Rect(rect.x + 66f * scale, rect.y + 24f * scale, rect.width - 150f * scale, 22f * scale),
                names.Count > 0 ? string.Join(" · ", names) : L("随机对手", "RANDOM RIVALS"),
                Label(scale * 0.86f, Color.white, FontStyle.Bold));
            string desc = names.Count == 0
                ? (kind == GameModeKind.PercentBattle
                    ? L("每局从球星池随机抽一位对手", "One random rival every run")
                    : L("每局随机抽 2~3 名对手", "2-3 random rivals every run"))
                : kind == GameModeKind.PercentBattle
                    ? L("已指定 1v1 对手", "1v1 rival locked")
                    : names.Count < max
                        ? string.Format(L("已指定 {0} 名 · 其余随机补位", "{0} locked · rest random"), names.Count)
                        : L("已指定 3 名对手", "3 rivals locked");
            GUI.Label(new Rect(rect.x + 66f * scale, rect.y + 44f * scale, rect.width - 150f * scale, 16f * scale),
                desc, Label(scale * 0.6f, new Color(0.7f, 0.76f, 0.88f)));
            if (Button(new Rect(rect.xMax - 78f * scale, rect.y + 16f * scale, 68f * scale, 34f * scale),
                L("换对手 ›", "CHANGE ›"), scale * 0.82f))
                OpenPicker(kind, mySpec, null);
        }

        // ---------------- main draw ----------------

        public void Draw(Rect safe, float scale)
        {
            Accent(safe, new Color(0.03f, 0.05f, 0.09f, 0.985f));
            AiBAGlassUiKit.DrawGlassPanel(safe);
            switch (screen)
            {
                case Screen.Picker: DrawPicker(safe, scale); break;
                case Screen.BattleIntro: DrawBattleIntro(safe, scale); break;
                case Screen.ContestIntro: DrawContestIntro(safe, scale); break;
            }
        }

        private void DrawPicker(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float top = safe.y + 18f * scale;
            if (Button(new Rect(x, top, 46f * scale, 32f * scale), "‹", scale * 1.2f))
            {
                Close();
                return;
            }
            GUI.Label(new Rect(x + 56f * scale, top - 2f * scale, w - 56f * scale, 16f * scale),
                "OPPONENTS", Label(scale * 0.64f, Coral, FontStyle.Bold));
            GUI.Label(new Rect(x + 56f * scale, top + 12f * scale, w - 56f * scale, 30f * scale),
                L("选择对手", "PICK YOUR RIVALS"), Label(scale * 1.3f, Color.white, FontStyle.Bold));
            string sub = mode == GameModeKind.PercentBattle
                ? L("百分大战 · 选 1 名对手，和你同场竞投", "Percent Battle · pick 1 rival to shoot alongside you")
                : L("三分大赛 · 最多选 3 名，没选满的位置随机补位",
                    "3PT Contest · up to 3 rivals; empty slots fill randomly");
            GUI.Label(new Rect(x, top + 40f * scale, w, 20f * scale),
                sub, Label(scale * 0.7f, new Color(0.74f, 0.8f, 0.9f)));
            float y = top + 66f * scale;

            int max = MaxSlots(mode);
            float slotGap = 8f * scale;
            float slotW = (w - slotGap * (max - 1)) / max;
            for (int i = 0; i < max; i++)
            {
                var slot = new Rect(x + (slotW + slotGap) * i, y, slotW, 50f * scale);
                LegendRosterSpec star = default;
                bool has = i < pending.Count && LegendRosterCatalog.TryGet(pending[i], out star);
                Accent(slot, has ? new Color(0.24f, 0.08f, 0.06f, 0.7f) : new Color(0.04f, 0.05f, 0.07f, 0.7f));
                Border(slot, has ? new Color(1f, 0.42f, 0.29f) : new Color(0.23f, 0.27f, 0.33f), 1.5f * scale);
                GUI.Label(new Rect(slot.x + 8f * scale, slot.y + 4f * scale, slot.width - 16f * scale, 14f * scale),
                    max > 1 ? L($"对手 {i + 1}", $"RIVAL {i + 1}") : L("对手", "RIVAL"),
                    Label(scale * 0.58f, has ? Coral : new Color(0.49f, 0.54f, 0.6f)));
                GUI.Label(new Rect(slot.x + 8f * scale, slot.y + 20f * scale, slot.width - 16f * scale, 22f * scale),
                    has ? star.DisplayName : L("随机", "RANDOM"),
                    Label(scale * 0.78f, has ? Color.white : new Color(0.49f, 0.54f, 0.6f), FontStyle.Bold));
            }
            y += 58f * scale;

            float actionsH = 52f * scale;
            float gridBottom = safe.yMax - actionsH - 66f * scale;
            var gridRect = new Rect(x, y, w, Mathf.Max(120f * scale, gridBottom - y));
            var innerW = w - 18f * scale;
            float cardGap = 8f * scale;
            float cardW = (innerW - cardGap) * 0.5f;
            float cardH = 92f * scale;
            int rows = Mathf.CeilToInt(PoolCache.Count / 2f);
            gridScroll = GUI.BeginScrollView(gridRect, gridScroll,
                new Rect(0f, 0f, innerW, rows * (cardH + cardGap) + 4f * scale));
            for (int i = 0; i < PoolCache.Count; i++)
            {
                var star = PoolCache[i];
                var cell = new Rect((i % 2) * (cardW + cardGap), (i / 2) * (cardH + cardGap), cardW, cardH);
                DrawOpponentCard(cell, scale, star, pending.IndexOf(star.Id), max);
            }
            GUI.EndScrollView();

            if (!string.IsNullOrEmpty(status) && Time.unscaledTime < statusUntil)
                GUI.Label(new Rect(x, gridBottom + 2f * scale, w, 18f * scale), status,
                    Label(scale * 0.66f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));

            float ay = safe.yMax - actionsH - 8f * scale;
            if (Button(new Rect(x, ay, w * 0.46f, actionsH), L("确认对手", "CONFIRM RIVALS"), scale, primary: true))
            {
                ConfirmPicks();
                return;
            }
            if (Button(new Rect(x + w * 0.48f, ay, w * 0.24f, actionsH), L("全部随机", "RANDOMIZE"), scale * 0.9f))
                ClearPicks();
            if (Button(new Rect(x + w * 0.74f, ay, w * 0.26f, actionsH), L("返回设置", "BACK"), scale * 0.9f))
                Close();
        }

        private void DrawOpponentCard(Rect cell, float scale, LegendRosterSpec star, int order, int max)
        {
            bool mine = SameId(star.Id, me.Id);
            bool on = order >= 0;
            var team = Hex(star.PrimaryHex, new Color(0.13f, 0.16f, 0.2f));
            var trim = Hex(star.SecondaryHex, new Color(0.47f, 0.9f, 1f));
            AiBAGlassUiKit.DrawGlassPanel(cell);
            var prev = GUI.color;
            GUI.color = new Color(team.r, team.g, team.b, mine ? 0.18f : 0.34f);
            GUI.DrawTexture(new Rect(cell.x + 2f * scale, cell.y + 2f * scale, cell.width - 4f * scale, cell.height - 4f * scale),
                Texture2D.whiteTexture);
            GUI.color = prev;
            Accent(new Rect(cell.x, cell.yMax - 4f * scale, cell.width * 0.55f, 4f * scale), team);
            Accent(new Rect(cell.x + cell.width * 0.55f, cell.yMax - 4f * scale, cell.width * 0.45f, 4f * scale), trim);
            Border(cell, on ? new Color(1f, 0.42f, 0.29f) : new Color(0.22f, 0.27f, 0.34f), (on ? 2f : 1f) * scale);
            if (order >= 0)
            {
                var badge = new Rect(cell.xMax - 30f * scale, cell.y + 6f * scale, 22f * scale, 22f * scale);
                Accent(badge, new Color(1f, 0.42f, 0.29f, 0.95f));
                GUI.Label(badge, max > 1 ? (order + 1).ToString() : "VS",
                    Label(scale * 0.7f, new Color(0.09f, 0.03f, 0.02f), FontStyle.Bold, TextAnchor.MiddleCenter));
            }
            float alpha = mine ? 0.38f : 1f;
            var prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 6f * scale, cell.width - 40f * scale, 14f * scale),
                $"#{star.JerseyNumber} · {L("三分", "3PT")} {star.Rating}", Label(scale * 0.6f, new Color(0.62f, 0.68f, 0.76f)));
            GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 22f * scale, cell.width - 16f * scale, 22f * scale),
                star.DisplayName, Label(scale * 0.82f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 44f * scale, cell.width - 16f * scale, 16f * scale),
                mine ? L("你的球员", "YOUR PLAYER") : star.ShotProfile.Label,
                Label(scale * 0.58f, mine ? Mint : new Color(0.6f, 0.68f, 0.78f)));
            GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 62f * scale, cell.width - 16f * scale, 18f * scale),
                Stars(star.Rating), Label(scale * 0.6f, Gold));
            GUI.color = prevColor;
            if (!mine && GUI.Button(cell, GUIContent.none, GUIStyle.none))
                TogglePick(star.Id);
        }

        private void DrawBackRow(Rect safe, float scale)
        {
            if (Button(new Rect(safe.x + 20f * scale, safe.y + 16f * scale, 46f * scale, 32f * scale), "‹", scale * 1.2f))
                Close();
        }

        // ---------------- battle intro ----------------

        private void DrawBattleIntro(Rect safe, float scale)
        {
            DrawBackRow(safe, scale);
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = safe.y + 16f * scale;
            GUI.Label(new Rect(x, y, w, 14f * scale), "PERCENT BATTLE · MATCHUP",
                Label(scale * 0.58f, Cyan, FontStyle.Bold, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(x, y + 14f * scale, w, 32f * scale),
                L($"先到 {FirstToScore} 分获胜", $"FIRST TO {FirstToScore} WINS"),
                Label(scale * 1.45f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
            y += 58f * scale;

            var rival = opponents.Count > 0 ? opponents[0] : me;
            float vsW = 54f * scale;
            float cardW = (w - vsW - 16f * scale) * 0.5f;
            float cardH = 232f * scale;
            DrawFighter(new Rect(x, y, cardW, cardH), scale, me, "YOU", true);
            DrawFighter(new Rect(x + cardW + vsW + 16f * scale, y, cardW, cardH), scale, rival, "RIVAL", false);
            var vs = new Rect(x + cardW + 8f * scale, y + cardH * 0.32f, vsW, 70f * scale);
            GUI.Label(new Rect(vs.x + 3f * scale, vs.y + 3f * scale, vs.width, 40f * scale), "VS",
                Label(scale * 1.9f, new Color(0.88f, 0.21f, 0.25f), FontStyle.BoldAndItalic, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(vs.x, vs.y, vs.width, 40f * scale), "VS",
                Label(scale * 1.9f, Color.white, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(vs.x, vs.y + 42f * scale, vs.width, 32f * scale),
                L($"先到\n{FirstToScore}", $"FIRST TO\n{FirstToScore}"),
                Label(scale * 0.56f, Gold, FontStyle.Bold, TextAnchor.UpperCenter));
            y += cardH + 10f * scale;

            var metrics = new Rect(x, y, w, 112f * scale);
            AiBAGlassUiKit.DrawGlassPanel(metrics);
            Accent(new Rect(metrics.x + 6f * scale, metrics.y + 8f * scale, metrics.width - 12f * scale, 1.5f * scale),
                new Color(0.21f, 0.26f, 0.33f, 0.9f));
            float rowY = metrics.y + 10f * scale;
            var mineProfile = me.ShotProfile;
            var rivalProfile = rival.ShotProfile;
            DrawMetricRow(new Rect(metrics.x + 8f * scale, rowY, metrics.width - 16f * scale, 30f * scale), scale,
                L("三分能力", "THREE"), me.Rating, rival.Rating);
            DrawMetricRow(new Rect(metrics.x + 8f * scale, rowY + 32f * scale, metrics.width - 16f * scale, 30f * scale), scale,
                L("投速", "SPEED"), MetricValue(mineProfile.Speed * 86.0), MetricValue(rivalProfile.Speed * 86.0));
            DrawMetricRow(new Rect(metrics.x + 8f * scale, rowY + 64f * scale, metrics.width - 16f * scale, 30f * scale), scale,
                L("甜区", "SWEET ZONE"), MetricValue(mineProfile.Window * 82.0), MetricValue(rivalProfile.Window * 82.0));
            y += 112f * scale + 10f * scale;

            // M31-3 · Web keeps the four spot chips on one row only when the card is wide enough
            // (styles.css .rr-chips relies on min-width with no shrinking). On a 390pt phone the
            // single row squeezed the labels into "投连 / 射区 / 3 彩球点5 / 中场 10", so the chips
            // wrap into two rows of two and drop one font step instead of clipping.
            float chipGap = 6f * scale;
            bool narrowChips = w < 420f * scale;
            int chipCols = narrowChips ? 2 : 4;
            float chipW = (w - chipGap * (chipCols - 1)) / chipCols;
            float chipFont = narrowChips ? 0.54f : 0.58f;
            string[] chips =
            {
                L("常规点 <b>3</b>", "NORMAL <b>3</b>"),
                L("彩球点 <b>5</b>", "MONEY <b>5</b>"),
                L("中场 <b>10</b>", "HALF-COURT <b>10</b>"),
                L("篮球可碰撞", "BALLS COLLIDE")
            };
            for (int i = 0; i < chips.Length; i++)
            {
                int col = i % chipCols;
                int row = i / chipCols;
                var chip = new Rect(x + (chipW + chipGap) * col, y + (30f * scale + chipGap) * row, chipW, 30f * scale);
                Accent(chip, new Color(0.06f, 0.09f, 0.13f, 0.88f));
                Border(chip, new Color(0.21f, 0.26f, 0.33f), 1f * scale);
                GUI.Label(new Rect(chip.x + 2f * scale, chip.y, chip.width - 4f * scale, chip.height),
                    chips[i], Label(scale * chipFont, new Color(0.79f, 0.84f, 0.9f), FontStyle.Normal, TextAnchor.MiddleCenter, rich: true));
            }
            y += (narrowChips ? 68f : 38f) * scale;

            var summary = new Rect(x, y, w, 30f * scale);
            Accent(summary, new Color(0.05f, 0.07f, 0.1f, 0.88f));
            Border(summary, new Color(0.18f, 0.22f, 0.28f), 1f * scale);
            GUI.Label(new Rect(summary.x + 10f * scale, summary.y, summary.width - 20f * scale, summary.height),
                (rulesOpen ? "▾ " : "▸ ") + L("查看完整规则", "FULL RULES"),
                Label(scale * 0.64f, Cyan, FontStyle.Bold));
            if (GUI.Button(summary, GUIContent.none, GUIStyle.none)) rulesOpen = !rulesOpen;
            y += summary.height + 4f * scale;

            if (rulesOpen)
            {
                string barLine = DifficultyPref() == 1
                    ? L("前 70% 显示投篮条，最后 30% 靠手感。", "Meter shows for the first 70%, then feel only.")
                    : L($"前 {MeterVisibleShots} 球显示投篮条，之后靠手感出手。",
                        $"Meter shows for the first {MeterVisibleShots} shots, then feel only.");
                string[] rules =
                {
                    L($"两人同时开投，率先达到 {FirstToScore} 分获胜。", $"Both shoot at once. First to {FirstToScore} wins."),
                    L("点击场上光圈切换投篮点；普通点和彩球点用完后需要恢复。",
                        "Tap court rings to switch spots. Normal and money spots refill after use."),
                    barLine,
                    L("对手与你同场竞投，空中的篮球可能碰撞改变结果。",
                        "Your rival shoots alongside you; airborne balls can collide and change results.")
                };
                var rulesRect = new Rect(x, y, w, 96f * scale);
                Accent(rulesRect, new Color(0.05f, 0.07f, 0.1f, 0.9f));
                Border(rulesRect, new Color(0.18f, 0.22f, 0.28f), 1f * scale);
                float lineY = rulesRect.y + 4f * scale;
                foreach (var line in rules)
                {
                    GUI.Label(new Rect(rulesRect.x + 10f * scale, lineY, rulesRect.width - 20f * scale, 22f * scale),
                        line, Label(scale * 0.58f, new Color(0.68f, 0.74f, 0.8f), FontStyle.Normal, TextAnchor.UpperLeft, wrap: true));
                    lineY += 23f * scale;
                }
                y += 100f * scale;
            }

            GUI.Label(new Rect(x, y, w, 20f * scale),
                L($"“{talkZh}”", $"“{talkEn}”"),
                Label(scale * 0.62f, Coral, FontStyle.Normal, TextAnchor.MiddleCenter));

            float startH = 50f * scale;
            var startRect = new Rect(safe.x + safe.width * 0.11f, safe.yMax - startH - 20f * scale, safe.width * 0.78f, startH);
            if (Button(startRect, L("开战!", "FIGHT!"), scale * 1.1f, primary: true))
            {
                var callback = onStart;
                Close();
                callback?.Invoke();
            }
        }

        private void DrawFighter(Rect rect, float scale, LegendRosterSpec star, string tag, bool meSide)
        {
            var team = Hex(star.PrimaryHex, new Color(0.15f, 0.23f, 0.34f));
            var trim = Hex(star.SecondaryHex, new Color(0.47f, 0.9f, 1f));
            AiBAGlassUiKit.DrawGlassPanel(rect);
            var prev = GUI.color;
            GUI.color = new Color(team.r, team.g, team.b, 0.52f);
            GUI.DrawTexture(new Rect(rect.x + 2f * scale, rect.y + 2f * scale, rect.width - 4f * scale, rect.height - 4f * scale),
                Texture2D.whiteTexture);
            GUI.color = prev;
            Border(rect, trim, 1.5f * scale);
            Accent(new Rect(rect.x, rect.yMax - 5f * scale, rect.width * 0.5f, 5f * scale), team);
            Accent(new Rect(rect.x + rect.width * 0.5f, rect.yMax - 5f * scale, rect.width * 0.5f, 5f * scale), trim);
            GUI.Label(new Rect(rect.x + 8f * scale, rect.y + 6f * scale, rect.width - 16f * scale, 14f * scale),
                tag, Label(scale * 0.58f, trim, FontStyle.Bold));

            var avatar = new Rect(rect.x + 8f * scale, rect.y + 22f * scale, rect.width - 16f * scale, rect.height - 88f * scale);
            Accent(avatar, new Color(0.02f, 0.04f, 0.07f, 0.8f));
            GUI.Label(new Rect(avatar.x, avatar.y + avatar.height * 0.5f - 26f * scale, avatar.width, 44f * scale),
                "#" + star.JerseyNumber,
                Label(scale * 2.0f, new Color(team.r * 0.5f + 0.35f, team.g * 0.5f + 0.35f, team.b * 0.5f + 0.35f),
                    FontStyle.Bold, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(avatar.x, avatar.y + avatar.height - 24f * scale, avatar.width, 16f * scale),
                "3D AVATAR", Label(scale * 0.5f, new Color(trim.r, trim.g, trim.b, 0.55f), FontStyle.Bold, TextAnchor.MiddleCenter));

            GUI.Label(new Rect(rect.x + 8f * scale, avatar.yMax + 4f * scale, rect.width - 16f * scale, 20f * scale),
                star.DisplayName, Label(scale * 0.9f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(rect.x + 8f * scale, avatar.yMax + 22f * scale, rect.width - 16f * scale, 16f * scale),
                $"#{star.JerseyNumber} · {star.ShotProfile.Label}", Label(scale * 0.58f, trim));
        }

        private void DrawMetricRow(Rect rect, float scale, string label, int mineValue, int rivalValue)
        {
            int mine = MetricValue(mineValue);
            int rival = MetricValue(rivalValue);
            float numW = 30f * scale;
            float labelW = 74f * scale;
            float barW = (rect.width - numW * 2f - labelW - 16f * scale) * 0.5f;
            var mineBar = new Rect(rect.x + numW, rect.y + rect.height * 0.5f - 5f * scale, barW, 9f * scale);
            var rivalBar = new Rect(rect.xMax - numW - barW, mineBar.y, barW, 9f * scale);
            GUI.Label(new Rect(rect.x, rect.y, numW, rect.height), mine.ToString(),
                Label(scale * 0.72f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(rect.x + numW + barW, rect.y, labelW, rect.height), label,
                Label(scale * 0.58f, new Color(0.81f, 0.87f, 0.93f), FontStyle.Normal, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(rect.xMax - numW, rect.y, numW, rect.height), rival.ToString(),
                Label(scale * 0.72f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
            Accent(new Rect(mineBar.x, mineBar.y, mineBar.width, mineBar.height), new Color(0.07f, 0.09f, 0.13f));
            Accent(new Rect(mineBar.xMax - mineBar.width * mine / 100f, mineBar.y, mineBar.width * mine / 100f, mineBar.height),
                new Color(0.49f, 0.99f, 0.42f));
            Accent(new Rect(rivalBar.x, rivalBar.y, rivalBar.width, rivalBar.height), new Color(0.07f, 0.09f, 0.13f));
            Accent(new Rect(rivalBar.x, rivalBar.y, rivalBar.width * rival / 100f, rivalBar.height),
                new Color(1f, 0.55f, 0.48f));
        }

        // ---------------- contest intro ----------------

        private void DrawContestIntro(Rect safe, float scale)
        {
            DrawBackRow(safe, scale);
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = safe.y + 16f * scale;
            GUI.Label(new Rect(x + 56f * scale, y - 2f * scale, w - 56f * scale, 30f * scale),
                L("对位介绍", "MATCHUP INTRO"), Label(scale * 1.4f, Color.white, FontStyle.Bold));
            int total = opponents.Count + 1;
            GUI.Label(new Rect(x + 56f * scale, y + 26f * scale, w - 56f * scale, 20f * scale),
                L($"今晚的像素之夜 · {total} 人半决赛 · 前 2 名晋级决赛",
                    $"Pixel night · {total}-player semifinal · top 2 advance"),
                Label(scale * 0.7f, new Color(0.6f, 0.67f, 0.74f)));
            GUI.Label(new Rect(x + 56f * scale, y + 44f * scale, w - 56f * scale, 20f * scale),
                L("出手顺序随机抽签 · 对手比赛全程直播", "Shooting order is drawn at random · rivals shoot live"),
                Label(scale * 0.7f, new Color(0.6f, 0.67f, 0.74f)));
            y += 72f * scale;

            float buttonsH = 50f * scale;
            float listBottom = safe.yMax - buttonsH - 34f * scale;
            var view = new Rect(x, y, w, Mathf.Max(160f * scale, listBottom - y));
            float innerW = w - 18f * scale;
            float cardH = 88f * scale;
            float lotteryH = 66f * scale;
            float contentH = (opponents.Count + 1) * (cardH + 8f * scale) + lotteryH + 20f * scale;
            introScroll = GUI.BeginScrollView(view, introScroll, new Rect(0f, 0f, innerW, contentH));
            float cy = 0f;
            for (int i = 0; i < opponents.Count; i++)
                cy = DrawContestCard(cy, innerW, scale, opponents[i], false, opponentTalkZh[i], opponentTalkEn[i]);
            cy = DrawContestCard(cy, innerW, scale, me, true, talkZh, talkEn);

            GUI.Label(new Rect(0f, cy, innerW, 18f * scale),
                L("出手顺序 · 随机抽签", "SHOOTING ORDER · RANDOM DRAW"),
                Label(scale * 0.62f, Gold, FontStyle.Bold));
            cy += 20f * scale;
            int count = lineup.Count;
            float gap = 6f * scale;
            float chipW = count > 1 ? (innerW - gap * (count - 1)) / count : innerW;
            for (int i = 0; i < count; i++)
            {
                var chip = new Rect((chipW + gap) * i, cy, chipW, 42f * scale);
                bool meChip = SameId(lineup[i].Id, me.Id);
                Accent(chip, meChip ? new Color(0.12f, 0.3f, 0.14f, 0.85f) : new Color(0.07f, 0.09f, 0.13f, 0.85f));
                Border(chip, meChip ? Mint : new Color(0.21f, 0.26f, 0.33f), 1f * scale);
                GUI.Label(new Rect(chip.x + 4f * scale, chip.y + 2f * scale, 22f * scale, 20f * scale),
                    (i + 1).ToString(), Label(scale * 0.85f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
                string tag = meChip ? L("你", "YOU") : $"#{lineup[i].JerseyNumber}";
                GUI.Label(new Rect(chip.x + 24f * scale, chip.y + 2f * scale, chip.width - 28f * scale, 20f * scale),
                    tag, Label(scale * 0.6f, meChip ? Mint : new Color(0.75f, 0.82f, 0.9f), FontStyle.Bold));
                GUI.Label(new Rect(chip.x + 4f * scale, chip.y + 20f * scale, chip.width - 8f * scale, 18f * scale),
                    meChip ? me.DisplayName : lineup[i].DisplayName,
                    Label(scale * 0.55f, Color.white));
            }
            GUI.EndScrollView();

            float by = safe.yMax - buttonsH - 20f * scale;
            if (Button(new Rect(x, by, w * 0.44f, buttonsH), L("热身练习 (3球)", "WARM-UP (3 BALLS)"), scale * 0.92f))
            {
                var practice = onPractice;
                Close();
                practice?.Invoke();
            }
            if (Button(new Rect(x + w * 0.46f, by, w * 0.54f, buttonsH), L("直接开赛 →", "START NOW →"), scale, primary: true))
            {
                var start = onStart;
                Close();
                start?.Invoke();
            }
        }

        private float DrawContestCard(float y, float w, float scale, LegendRosterSpec star, bool mine,
            string cardTalkZh, string cardTalkEn)
        {
            float h = 88f * scale;
            var card = new Rect(0f, y, w, h);
            AiBAGlassUiKit.DrawGlassPanel(card);
            Border(card, mine ? new Color(0.23f, 0.6f, 0.28f) : new Color(0.24f, 0.28f, 0.34f), (mine ? 2f : 1f) * scale);
            Accent(new Rect(card.x, card.yMax - 3f * scale, card.width, 3f * scale),
                mine ? Mint : Hex(star.SecondaryHex, new Color(0.47f, 0.9f, 1f)));
            GUI.Label(new Rect(card.x + 10f * scale, card.y + 6f * scale, card.width - 20f * scale, 22f * scale),
                mine ? L($"你 (YOU)  #{star.JerseyNumber}", $"YOU  #{star.JerseyNumber}")
                     : $"{star.DisplayName}  #{star.JerseyNumber}",
                Label(scale * 0.86f, mine ? Mint : Color.white, FontStyle.Bold));
            GUI.Label(new Rect(card.x + 10f * scale, card.y + 8f * scale, card.width - 20f * scale, 18f * scale),
                Stars(star.Rating), Label(scale * 0.66f, Gold, FontStyle.Normal, TextAnchor.MiddleRight));
            GUI.Label(new Rect(card.x + 10f * scale, card.y + 28f * scale, card.width - 20f * scale, 16f * scale),
                L($"三分能力 {star.Rating}", $"3PT RATING {star.Rating}"),
                Label(scale * 0.6f, new Color(0.6f, 0.67f, 0.74f)));
            GUI.Label(new Rect(card.x + 10f * scale, card.y + 46f * scale, card.width - 20f * scale, 30f * scale),
                mine ? $"{star.DisplayName} · {star.ShotProfile.Label} · {L("弧线", "ARC")} {Mathf.RoundToInt((float)star.ShotProfile.Arc * 100f)}%"
                     : L($"“{cardTalkZh}”", $"“{cardTalkEn}”"),
                Label(scale * 0.6f, mine ? new Color(0.77f, 0.99f, 0.75f) : Coral, FontStyle.Normal,
                    TextAnchor.UpperLeft, wrap: true));
            return y + h + 8f * scale;
        }
    }
}
