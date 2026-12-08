using System;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-20: mode rule cards behind every menu "i" button and the first-run coach-mark
    /// bubbles. Ports src/ui/menu.js showModeInfo() copy plus the one-shot tips from
    /// src/ui/onboarding.js, with the same aiba_onboard_v2 persistence semantics.
    /// </summary>
    public sealed class AiBAModeInfoAndOnboardUI : MonoBehaviour
    {
        private const string PrefKey = "aiba_onboard_v2";
        public const int HintDismissSuccessThreshold = 2; // D-01 product decision: dismiss after 2 successful shots

        [Serializable]
        private sealed class OnboardState
        {
            public int welcome;
            public int hold;
            public int sweet;
            public int hintDone;
            public int shots;
            public int successfulShots;
            public int battle;
            public int rush;
        }

        private sealed class Card
        {
            public string Title;
            public string[] Lines;
            public string ActionZh;
            public string ActionEn;
            public GameModeKind Mode;
            public int ActionTone; // 0 green, 1 gold, 2 red
        }

        private static readonly Color Dim = new Color(0.016f, 0.024f, 0.047f, 0.82f);
        private static readonly Color Ink = new Color(0.106f, 0.106f, 0.141f, 1f);          // #1b1b24
        private static readonly Color InkRing = new Color(0.290f, 0.290f, 0.369f, 1f);      // #4a4a5e
        private static readonly Color CardFill = new Color(0.137f, 0.137f, 0.180f, 1f);     // #23232e
        private static readonly Color Gold = new Color(1f, 0.824f, 0.247f, 1f);             // #ffd23f
        private static readonly Color Mint = new Color(0.49f, 0.99f, 0.42f);                // #7CFC6B
        private static readonly Color Body = new Color(0.933f, 0.969f, 1f, 1f);
        private static readonly Color Meta = new Color(0.557f, 0.639f, 0.722f, 1f);
        private static readonly Color BubbleBg = new Color(0.020f, 0.035f, 0.063f, 0.88f);

        private OnboardState seen = new OnboardState();
        private string openMode;

        private string tipText;
        private float tipUntil;
        private bool tipVisible;
        private GameModeKind tipScene;
        private bool tipSceneSet;

        private float pendingAt = -1f;
        private float pendingExpires = -1f;
        private string pendingText;
        private float pendingMs;
        private GameModeKind pendingScene;
        private bool holdTipShownThisRun;
        private float hintDoneAt = -1f;
        private bool stateLoaded;

        public bool IsHintDone
        {
            get { EnsureLoaded(); return seen.hintDone != 0; }
        }
        public int SuccessfulShots
        {
            get { EnsureLoaded(); return seen.successfulShots; }
        }
        public bool IsTipVisible => tipVisible;
        public float TipUntil => tipUntil;
        public float BottomHintAlpha
        {
            get
            {
                EnsureLoaded();
                if (seen.hintDone == 0) return 1f;
                if (hintDoneAt < 0f) return 0f;
                return Mathf.Clamp01(1f - (Time.unscaledTime - hintDoneAt) / 0.6f);
            }
        }

        private static bool Zh => AiBALocalization.Current == AiBALanguage.ZhCN;
        private static string L(string zh, string en) => Zh ? zh : en;

        public static AiBAModeInfoAndOnboardUI Ensure(GameObject host) =>
            host.GetComponent<AiBAModeInfoAndOnboardUI>() ?? host.AddComponent<AiBAModeInfoAndOnboardUI>();

        public static bool TryModeFor(string key, out GameModeKind mode)
        {
            switch (key)
            {
                case "battle": mode = GameModeKind.PercentBattle; return true;
                case "contest": mode = GameModeKind.ThreePointContest; return true;
                case "lastshot": mode = GameModeKind.LastShot; return true;
                case "panoramic": mode = GameModeKind.Panoramic; return true;
                case "rackrush": mode = GameModeKind.RackRushClassic; return true;
                default: mode = GameModeKind.RackRushClassic; return false;
            }
        }

        private void Awake() => EnsureLoaded();

        private void EnsureLoaded()
        {
            if (stateLoaded) return;
            stateLoaded = true;
            Load();
        }

        private void Load()
        {
            var json = PlayerPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var parsed = JsonUtility.FromJson<OnboardState>(json);
                if (parsed != null)
                {
                    seen = parsed;
                    if (seen.hintDone != 0) hintDoneAt = -999f;
                }
            }
            catch (Exception) { seen = new OnboardState(); }
        }

        public void RecordSuccessfulShot()
        {
            EnsureLoaded();
            seen.successfulShots++;
            if (seen.hintDone == 0 && seen.successfulShots >= HintDismissSuccessThreshold)
            {
                seen.hintDone = 1;
                hintDoneAt = Time.unscaledTime;
            }
            Persist();
        }

        public void ResetOnboarding()
        {
            stateLoaded = true;
            seen = new OnboardState();
            holdTipShownThisRun = false;
            hintDoneAt = -1f;
            HideTip();
            try
            {
                PlayerPrefs.DeleteKey(PrefKey);
                PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        private void Persist()
        {
            try
            {
                PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(seen));
                if (seen.hintDone != 0) PlayerPrefs.Save();
            }
            catch (Exception) { }
        }

        private void Mark(ref int flag)
        {
            flag = 1;
            Persist();
        }

        public bool IsOpen => !string.IsNullOrEmpty(openMode);

        public void Open(string key)
        {
            if (!TryModeFor(key, out _)) return;
            openMode = key;
        }

        public void Close() => openMode = null;

        /* ------------------------------------------------------------------ menu */

        public void DrawBadge(Rect rect, float scale)
        {
            float radius = rect.height * 0.5f;
            RoundFill(rect, new Color(0.118f, 0.157f, 0.196f, 1f), radius);
            RoundFill(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f),
                new Color(0.078f, 0.114f, 0.153f, 1f), Mathf.Max(1f, radius - 1f));
            Label(rect, "i", Mathf.Max(9, Mathf.RoundToInt(11f * scale)), new Color(0.863f, 0.910f, 0.957f),
                FontStyle.Bold, TextAnchor.MiddleCenter, false);
        }

        public bool DrawInfoButton(Rect rect, float scale)
        {
            DrawBadge(rect, scale);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public void Draw(Rect safe, float scale, Action<GameModeKind> enterMode)
        {
            if (!IsOpen) return;
            var card = CardFor(openMode);
            if (card == null)
            {
                openMode = null;
                return;
            }

            Fill(safe, Dim);
            if (GUI.Button(safe, GUIContent.none, GUIStyle.none)) { }

            float boxW = Mathf.Min(safe.width - 28f * scale, 560f * scale);
            float padX = 18f * scale;
            float padY = 20f * scale;
            float innerW = boxW - padX * 2f;

            var titleStyle = RichStyle(Mathf.Max(17, Mathf.RoundToInt(22f * scale)), Gold,
                FontStyle.Bold, TextAnchor.UpperCenter, innerW);
            var bodyStyle = RichStyle(Mathf.Max(11, Mathf.RoundToInt(13.5f * scale)), Body,
                FontStyle.Normal, TextAnchor.UpperLeft, innerW - 24f * scale);

            float titleH = 34f * scale;
            float contentH = 0f;
            var cardHeights = new float[card.Lines.Length];
            for (int i = 0; i < card.Lines.Length; i++)
            {
                cardHeights[i] = bodyStyle.CalcHeight(new GUIContent(card.Lines[i]), innerW - 24f * scale) + 26f * scale;
                contentH += cardHeights[i] + (i > 0 ? 9f * scale : 0f);
            }

            float actionH = 52f * scale;
            float boxH = padY * 2f + titleH + 10f * scale + contentH + 14f * scale + actionH;

            var box = new Rect(safe.center.x - boxW * 0.5f, safe.center.y - boxH * 0.5f, boxW, boxH);
            Fill(new Rect(box.x + 4f * scale, box.y + 10f * scale, box.width, box.height), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(box.x - 3f * scale, box.y - 3f * scale, box.width + 6f * scale, box.height + 6f * scale), InkRing);
            Fill(new Rect(box.x - 4f * scale, box.y - 4f * scale, box.width + 8f * scale, box.height + 8f * scale), Color.black);
            Fill(new Rect(box.x, box.y, box.width, box.height), Ink);

            float x = box.x + padX;
            float y = box.y + padY;
            GUI.Label(new Rect(x, y, innerW, titleH), card.Title, titleStyle);
            y += titleH + 10f * scale;

            for (int i = 0; i < card.Lines.Length; i++)
            {
                var line = new Rect(x, y, innerW, cardHeights[i]);
                RoundFill(new Rect(line.x - 2f * scale, line.y - 2f * scale, line.width + 4f * scale, line.height + 4f * scale),
                    new Color(0.169f, 0.208f, 0.282f, 1f), 6f * scale);
                RoundFill(line, CardFill, 6f * scale);
                GUI.Label(new Rect(line.x + 12f * scale, line.y + 13f * scale, line.width - 24f * scale, line.height - 26f * scale),
                    card.Lines[i], bodyStyle);
                y += line.height + (i > 0 ? 9f * scale : 0f);
            }

            y += 14f * scale;
            var (top, mid, bot) = card.ActionTone == 2
                ? (new Color(1f, 0.482f, 0.420f), new Color(0.839f, 0.231f, 0.180f), new Color(0.612f, 0.141f, 0.098f))
                : card.ActionTone == 1
                    ? (new Color(1f, 0.824f, 0.247f), new Color(0.910f, 0.647f, 0.118f), new Color(0.725f, 0.478f, 0.063f))
                    : (new Color(0.475f, 0.878f, 0.416f), new Color(0.247f, 0.639f, 0.216f), new Color(0.173f, 0.478f, 0.149f));
            float buttonGap = 10f * scale;
            float primaryW = Mathf.Min(innerW * 0.44f, 230f * scale);
            float backW = Mathf.Min(120f * scale, innerW - primaryW - buttonGap);
            float startX = x + (innerW - (primaryW + buttonGap + backW)) * 0.5f;
            float buttonY = y;
            if (ChunkyButton(new Rect(startX, buttonY, primaryW, actionH), L(card.ActionZh, card.ActionEn), scale,
                    top, mid, bot, Mathf.Max(13, Mathf.RoundToInt(15f * scale))))
            {
                var mode = card.Mode;
                openMode = null;
                enterMode?.Invoke(mode);
            }
            if (ChunkyButton(new Rect(startX + primaryW + buttonGap, buttonY, backW, actionH), L("返回封面", "BACK TO COVER"), scale,
                    new Color(0.286f, 0.318f, 0.369f), new Color(0.212f, 0.243f, 0.294f), new Color(0.161f, 0.188f, 0.231f),
                    Mathf.Max(11, Mathf.RoundToInt(13f * scale))))
                openMode = null;
        }

        private static Card CardFor(string key)
        {
            bool zh = Zh;
            switch (key)
            {
                case "battle":
                    return new Card
                    {
                        Title = zh ? "百分大战 100" : "PERCENT BATTLE 100",
                        ActionZh = "开始百分大战", ActionEn = "START PERCENT BATTLE",
                        Mode = GameModeKind.PercentBattle, ActionTone = 0,
                        Lines = zh
                            ? new[]
                            {
                                "两人同时开投，先到 <b><color=#FFD23F>100</color></b> 分获胜。五个常规点每球 <b><color=#FFD23F>3</color></b> 分，两个彩球点每球 <b><color=#FFD23F>5</color></b> 分，中场命中 <b><color=#FFD23F>10</color></b> 分。",
                                "新秀难度在比赛前 <b><color=#FFD23F>70%</color></b> 显示投篮条；更高难度只保留前 <b><color=#FFD23F>5</color></b> 球。后程靠出手手感完成比赛。"
                            }
                            : new[]
                            {
                                "Both sides shoot at once. First to <b><color=#FFD23F>100</color></b> wins. Five regular spots are worth <b><color=#FFD23F>3</color></b>, two money spots <b><color=#FFD23F>5</color></b>, and a logo shot from half court <b><color=#FFD23F>10</color></b>.",
                                "Rookie shows the meter for the first <b><color=#FFD23F>70%</color></b>; higher tiers only for the first <b><color=#FFD23F>5</color></b> shots. Finish the run on feel."
                            }
                    };
                case "rackrush":
                    return new Card
                    {
                        Title = zh ? "RACK RUSH · 投篮机挑战" : "RACK RUSH · ARCADE",
                        ActionZh = "选择投篮机玩法", ActionEn = "CHOOSE RACK RUSH MODE",
                        Mode = GameModeKind.RackRushClassic, ActionTone = 1,
                        Lines = zh
                            ? new[]
                            {
                                "进入后先选难度，再选择子模式：<b><color=#FFD23F>闯关挑战</color></b> 或 <b><color=#FFD23F>百分竞速</color></b>。",
                                "闯关挑战是逐关达标刷总分；百分竞速是普通球 <b><color=#FFD23F>3</color></b> 分、彩球 <b><color=#FFD23F>4</color></b> 分，达成 <b><color=#FFD23F>100</color></b> 分立刻停表，比谁更快。"
                            }
                            : new[]
                            {
                                "Pick a difficulty, then a mode: <b><color=#FFD23F>CLASSIC</color></b> levels or <b><color=#FFD23F>SPEED 100</color></b>.",
                                "Classic clears level targets for a high score. Speed 100 scores <b><color=#FFD23F>3</color></b> per normal ball and <b><color=#FFD23F>4</color></b> per money ball; the clock stops at <b><color=#FFD23F>100</color></b>."
                            }
                    };
                case "lastshot":
                    return new Card
                    {
                        Title = zh ? "每日挑战 · 绝杀时刻" : "DAILY · THE LAST SHOT",
                        ActionZh = "进入今日挑战", ActionEn = "ENTER TODAY'S CHALLENGE",
                        Mode = GameModeKind.LastShot, ActionTone = 2,
                        Lines = zh
                            ? new[]
                            {
                                "第一人称站在三分线外，先看 <b><color=#FFD23F>5</color></b> 秒现场：队友持球推进、对手包夹，最后把球分给你。",
                                "比赛钟走完前必须出手。<b><color=#FFD23F>进了算完成，失手当天结束</color></b>。每天只有 <b><color=#FFD23F>1</color></b> 次正式机会，另有不计成绩的练习模式。"
                            }
                            : new[]
                            {
                                "First person beyond the arc. Watch <b><color=#FFD23F>5</color></b> seconds of live play: your teammate pushes, the defense collapses, then the ball finds you.",
                                "You must release before the clock hits zero. <b><color=#FFD23F>Make it to clear the day; a miss ends it</color></b>. <b><color=#FFD23F>1</color></b> scored attempt per day, plus an unscored practice run."
                            }
                    };
                case "panoramic":
                    return new Card
                    {
                        Title = zh ? "全景投篮 · 云台环绕" : "PANORAMIC · GIMBAL ORBIT",
                        ActionZh = "进入全景投篮", ActionEn = "ENTER PANORAMIC",
                        Mode = GameModeKind.Panoramic, ActionTone = 0,
                        Lines = zh
                            ? new[]
                            {
                                "将手机夹在<b><color=#FFD23F>水平自动跟踪云台</color></b>上，绕着起始点走动时云台会带动手机旋转；游戏内<b><color=#FFD23F>球场与篮筐保持不动</color></b>，你的球员与视角会沿三分线同步环绕换位。",
                                "支持 iOS 陀螺仪（需 HTTPS 并授予方向权限）；出手蓄力与滞空期间自动锁定站位。无云台时可在「游戏设置」中开启<b><color=#FFD23F>全景模拟滑块</color></b>体验。",
                                "体感模式可先自由走位。停稳后<b><color=#FFD23F>单手举到脸侧稍停一下</color></b>叫队友传球，接稳后双手合到腰前蓄力，再抬手出手。"
                            }
                            : new[]
                            {
                                "Clamp the phone to a <b><color=#FFD23F>horizontal tracking gimbal</color></b>: walking the arc turns the phone while the <b><color=#FFD23F>court and rim stay fixed</color></b>, so your player and view orbit the three-point line.",
                                "iOS gyro is supported over HTTPS with motion permission. Stance locks while charging and in flight. No gimbal? Enable the <b><color=#FFD23F>panorama slider</color></b> in GAME SETTINGS.",
                                "In motion mode, walk freely, then <b><color=#FFD23F>raise one hand to your face</color></b> to call for the pass, catch, charge at your waist, and shoot."
                            }
                    };
                default:
                    return new Card
                    {
                        Title = zh ? "三分挑战" : "3PT CONTEST",
                        ActionZh = "开始三分挑战", ActionEn = "START 3PT CONTEST",
                        Mode = GameModeKind.ThreePointContest, ActionTone = 1,
                        Lines = zh
                            ? new[]
                            {
                                "经典三分赛规则：<b><color=#FFD23F>70</color></b> 秒，<b><color=#FFD23F>5</color></b> 个普通球架，外加 <b><color=#FFD23F>2</color></b> 个深远点。花球和深远球更值钱。",
                                "按住蓄力，松开出手。新秀难度最后 <b><color=#FFD23F>30%</color></b> 也会隐藏投篮条，更高难度更早进入手感投篮。"
                            }
                            : new[]
                            {
                                "Classic rules: <b><color=#FFD23F>70</color></b> seconds, <b><color=#FFD23F>5</color></b> regular racks plus <b><color=#FFD23F>2</color></b> deep spots. Money balls and deep balls score more.",
                                "Hold to charge, release to shoot. Rookie hides the meter for the last <b><color=#FFD23F>30%</color></b>; higher tiers go to feel earlier."
                            }
                    };
            }
        }

        /* -------------------------------------------------------------- onboarding */

        public void Tick(GameModeKind mode, bool playing, bool canShoot, bool charging, int shots)
        {
            EnsureLoaded();
            if (!playing)
            {
                holdTipShownThisRun = false;
                HideTip();
                return;
            }

            float now = Time.unscaledTime;

            if (pendingAt >= 0f && pendingScene == mode)
            {
                if (now >= pendingAt && now <= pendingExpires)
                {
                    ShowTip(pendingText, pendingMs, mode);
                    pendingAt = -1f;
                }
                else if (now > pendingExpires)
                {
                    pendingAt = -1f;
                }
            }
            else if (pendingAt >= 0f)
            {
                pendingAt = -1f;
            }

            if (seen.hold == 0 && !holdTipShownThisRun && canShoot && !charging)
            {
                holdTipShownThisRun = true;
                ShowTip(L("按住屏幕蓄力 · 松开出手", "HOLD TO CHARGE · RELEASE TO SHOOT"), 6000f, mode);
            }

            if (seen.hold == 0 && charging)
            {
                Mark(ref seen.hold);
                HideTip();
            }

            // P0-06: Web onboarding.js:163-164 是「先 mark('sweet') 再 tipLater」的一次性提示。
            // 旧实现漏了 Mark(ref seen.sweet)，导致 4.2s 提示到期后条件重新成立，每秒重复排程，
            // 底部教学横幅从此死锁常驻 → 生产包里出现永久不消失的黑框与重复提示字。
            if (seen.sweet == 0 && seen.hold != 0 && shots > 0)
            {
                Mark(ref seen.sweet);
                Schedule(0.7f, L("力量条停在<color=#7CFC6B>绿色甜区</color>就是空心",
                    "STOP THE METER IN THE <color=#7CFC6B>GREEN SWEET ZONE</color> FOR A SWISH"), 4200f, mode);
            }

            if (seen.battle == 0 && mode == GameModeKind.PercentBattle)
            {
                Mark(ref seen.battle);
                Schedule(1.4f, L("点击场上光圈移动点位 · 先到 <color=#FFD23F>100</color> 分",
                    "TAP A COURT RING TO MOVE SPOTS · FIRST TO <color=#FFD23F>100</color>"), 5200f, mode);
            }

            if (seen.rush == 0 && (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100))
            {
                Mark(ref seen.rush);
                Schedule(1.4f, L("投篮机连续供球 · 跟上节奏连续出手",
                    "RACK RUSH FEEDS NONSTOP · KEEP UP THE RHYTHM"), 4600f, mode);
            }

            if (seen.hintDone == 0 && seen.successfulShots >= HintDismissSuccessThreshold)
            {
                hintDoneAt = Time.unscaledTime;
                Mark(ref seen.hintDone);
            }
        }

        private void Schedule(float delay, string text, float ms, GameModeKind scene)
        {
            pendingAt = Time.unscaledTime + delay;
            pendingExpires = pendingAt + 6f;
            pendingText = text;
            pendingMs = ms;
            pendingScene = scene;
        }

        private void ShowTip(string text, float ms, GameModeKind scene)
        {
            if (string.IsNullOrEmpty(text)) return;
            tipText = text;
            tipUntil = Time.unscaledTime + ms * 0.001f;
            tipVisible = true;
            tipScene = scene;
            tipSceneSet = true;
        }

        private void HideTip()
        {
            tipVisible = false;
            tipSceneSet = false;
            tipText = null;
        }

        public void DrawTip(Rect safe, float scale, bool playing, GameModeKind mode)
        {
            if (!playing || !tipVisible || !tipSceneSet) return;
            if (mode != tipScene)
            {
                HideTip();
                return;
            }
            if (Time.unscaledTime >= tipUntil)
            {
                HideTip();
                return;
            }

            // 1:1 对齐 Web styles.css:54 `#hint{position:absolute;bottom:max(14px,...);left:50%;
            // font-size:12px;color:#ddd;text-shadow:2px 2px 0 #000;text-align:center;font-weight:bold;width:92%}`
            // —— 纯文字 + 硬投影，无底色、无左侧金条。旧实现的半透明深色圆角底就是
            //    公告板点名的「常驻底部教学黑框」，属于 Web 无对应的额外强叠加 HUD，必须删掉。
            float w = safe.width * 0.92f;
            int fontSize = Mathf.Max(11, Mathf.RoundToInt(12f * scale));
            var style = RichStyle(fontSize, new Color(0.867f, 0.867f, 0.867f, 1f), FontStyle.Bold,
                TextAnchor.MiddleCenter, w);
            float textH = Mathf.Max(16f * scale, style.CalcHeight(new GUIContent(tipText), w));
            float bottomInset = Mathf.Max(14f * scale, safe.height * 0.014f);
            var textRect = new Rect(safe.center.x - w * 0.5f, safe.yMax - bottomInset - textH, w, textH);

            var shadowStyle = new GUIStyle(style);
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.92f);
            float sh = Mathf.Max(1f, 2f * scale);
            GUI.Label(new Rect(textRect.x + sh, textRect.y + sh, textRect.width, textRect.height), tipText, shadowStyle);
            GUI.Label(textRect, tipText, style);
        }

        /* ------------------------------------------------------------------ paint */

        private static GUIStyle RichStyle(int fontSize, Color color, FontStyle fontStyle, TextAnchor anchor, float wrapWidth)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                richText = true,
                wordWrap = true,
                alignment = anchor,
                clipping = TextClipping.Clip,
                normal = { textColor = color }
            };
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

        private static void RoundFill(Rect rect, Color color, float radius)
        {
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(rect.width, rect.height) * 0.5f);
            if (radius < 1f)
            {
                Fill(rect, color);
                return;
            }
            int steps = Mathf.Clamp(Mathf.CeilToInt(radius), 2, 14);
            float rowH = radius / steps;
            Fill(new Rect(rect.x, rect.y + radius, rect.width, rect.height - radius * 2f), color);
            for (int i = 0; i < steps; i++)
            {
                float dy = radius - (i + 0.5f) * rowH;
                float inset = radius - Mathf.Sqrt(Mathf.Max(0f, radius * radius - dy * dy));
                Fill(new Rect(rect.x + inset, rect.y + i * rowH, rect.width - inset * 2f, rowH + 0.5f), color);
                Fill(new Rect(rect.x + inset, rect.yMax - (i + 1) * rowH, rect.width - inset * 2f, rowH + 0.5f), color);
            }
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
