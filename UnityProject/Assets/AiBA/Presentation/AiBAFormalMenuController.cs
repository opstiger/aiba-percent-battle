using System;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-14 formal glassmorphism shell: cover menu, three-tier difficulty page, player locker grid
    /// and 15-court picker. Ports the frozen web flow (src/ui/menu.js, src/player-select.js,
    /// src/ui/setup.js) onto the existing IMGUI glass kit; gameplay stays untouched.
    /// </summary>
    public sealed class AiBAFormalMenuController : MonoBehaviour
    {
        public enum Page { Main, Difficulty, RackRushSubMode, Locker, Custom, Gear, Venues }

        private const string DifficultyPrefKey = "aiba_difficulty_v1";

        public Page CurrentPage { get; private set; } = Page.Main;
        public bool ShowsCover => CurrentPage == Page.Main;
        public int SelectedRackRushSpot => selectedRackRushSpot;
        public LegendRosterSpec ActivePlayerSpec => RosterSpecFor(roster != null ? roster.ActiveIndex : 0);

        private TrainingGymRackRushDriver driver;
        private VenuePresetManager venues;
        private PlayerRosterSwitcher roster;
        private AiBAGearEquipController gear;
        private AiBALocker3DPreviewRig customRig;
        private AiBAPregameCardController pregame;
        private AiBAModeInfoAndOnboardUI modeInfo;
        private AiBALeaderboardPanelController leaderboard;
        private Action startGame;
        private Action retrySync;

        private ShotDifficulty difficulty = ShotDifficulty.Normal;
        private int selectedRackRushSpot = 2;
        private Vector2 lockerScroll;
        private Vector2 customScroll;
        private Vector2 gearScroll;
        private Vector2 venueScroll;
        private string customStatus;
        private float customStatusUntil;
        private int bestScore;
        private int totalRuns;
        private int pendingRetries;
        private float profileRefreshAt;

        // Wave-1 avatar prefabs mapped onto the frozen CLASSIC_LEGENDS catalog for rating/copy.
        private static readonly string[] RosterCatalogIds =
        {
            "curry", "", "", "", "t01", "v15", "a03", "curry", "", "", ""
        };

        private static readonly Color Gold = new Color(1f, 0.78f, 0.26f);
        private static readonly Color Mint = new Color(0.49f, 0.99f, 0.42f);
        private static readonly Color Ink = new Color(0.05f, 0.08f, 0.13f, 0.92f);

        public void Bind(
            TrainingGymRackRushDriver liveDriver,
            VenuePresetManager venueManager,
            PlayerRosterSwitcher rosterSwitcher,
            Action onStart,
            Action onRetrySync)
        {
            driver = liveDriver;
            venues = venueManager;
            roster = rosterSwitcher;
            startGame = onStart;
            retrySync = onRetrySync;
            gear = GetComponent<AiBAGearEquipController>() ?? gameObject.AddComponent<AiBAGearEquipController>();
            customRig = AiBALocker3DPreviewRig.Ensure(gameObject);
            pregame = AiBAPregameCardController.Ensure(gameObject);
            modeInfo = AiBAModeInfoAndOnboardUI.Ensure(gameObject);
            leaderboard = AiBALeaderboardPanelController.Ensure(gameObject);
            difficulty = (ShotDifficulty)PlayerPrefs.GetInt(DifficultyPrefKey, (int)ShotDifficulty.Normal);
            if (driver != null) driver.SetDifficulty(difficulty);
            gear.ApplyNow();
            RefreshProfile(force: true);
        }

        public void OpenMain() => CurrentPage = Page.Main;
        public void OpenPageForVerify(Page page) => CurrentPage = page;
        public void OpenDifficulty() => CurrentPage = Page.Difficulty;
        public void OpenLocker() => CurrentPage = Page.Locker;

        /// <summary>
        /// UI-FINISH · 堵死「首页齿轮 → 球员 → 确认上场」旁路：旧实现确认后直接落回 Page.Difficulty，
        /// 会在非赛前上下文里露出「装备工坊 / 随机对手 MATCHUP」两段。现在确认上场统一回首页并清掉预置比赛卡，
        /// 想开局必须从首页重新点模式，链路只有一条。
        /// </summary>
        private void ConfirmStarter()
        {
            NotifyGameStarted();
            CurrentPage = Page.Main;
        }
        public void OpenCustom() => CurrentPage = Page.Custom;
        public void OpenGear() => CurrentPage = Page.Gear;
        public void OpenVenues() => CurrentPage = Page.Venues;
        public void NotifyGameStarted()
        {
            pregame?.Close();
            CurrentPage = Page.Main;
            customRig?.SetPreviewEnabled(false);
        }

        private void RefreshProfile(bool force = false)
        {
            if (!force && Time.unscaledTime < profileRefreshAt) return;
            profileRefreshAt = Time.unscaledTime + 1f;
            var profile = PersistenceLeaderboardBridge.Current.GetProfile();
            bestScore = profile.bestRackRushScore;
            totalRuns = profile.totalRuns;
            pendingRetries = profile.pendingRetryCount;
        }

        private static string L(string zh, string en) =>
            AiBALocalization.Current == AiBALanguage.ZhCN ? zh : en;

        private static GUIStyle Label(float scale, Color color, FontStyle style = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * scale),
                fontStyle = style,
                alignment = anchor,
                wordWrap = wrap,
                normal = { textColor = color }
            };
        }

        private static void DrawSharpWebPanel(Rect rect)
        {
            // 1:1 Web styles.css dark esports sharp-edged panel (#151a20 / #0d121a + 1.5px #38485c border + drop shadow)
            WebParityHudRenderer.DrawBorderedBox(rect, new Color(0.067f, 0.086f, 0.118f, 0.94f), new Color(0.24f, 0.31f, 0.40f, 0.92f), 1.5f);
            WebParityHudRenderer.FillRect(new Rect(rect.x + 2f, rect.y + 1.5f, rect.width - 4f, 1.5f), new Color(0.86f, 0.92f, 1f, 0.14f));
        }

        private static bool GlassButton(Rect rect, string label, float scale, bool primary = false, bool active = false)
        {
            // 1:1 Web styles.css sharp beveled button (zero rounded IMGUI capsules!)
            Color fill = primary
                ? new Color(0.88f, 0.72f, 0.42f, 1f)
                : (active ? new Color(0.11f, 0.25f, 0.32f, 0.96f) : new Color(0.095f, 0.130f, 0.180f, 0.94f));
            Color border = primary
                ? new Color(1f, 0.94f, 0.76f, 0.95f)
                : (active ? new Color(0.47f, 0.91f, 1f, 0.92f) : new Color(0.32f, 0.40f, 0.50f, 0.88f));
            Color txtColor = primary ? new Color(0.14f, 0.09f, 0.02f, 1f) : new Color(0.95f, 0.97f, 1f, 1f);
            WebParityHudRenderer.DrawBorderedBox(rect, fill, border, 1.5f);
            WebParityHudRenderer.FillRect(new Rect(rect.x + 2f, rect.y + 1.5f, rect.width - 4f, 1.5f),
                primary ? new Color(1f, 0.98f, 0.90f, 0.75f) : new Color(1f, 1f, 1f, 0.16f));
            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(10, Mathf.RoundToInt(13.5f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = txtColor }
            };
            if (primary) GUI.Label(rect, label, st);
            else WebParityHudRenderer.DrawShadowLabel(rect, label, st, 1.2f * scale);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public void Draw(Rect safe, float scale)
        {
            RefreshProfile();
            customRig?.SetPreviewEnabled(CurrentPage == Page.Custom);
            if (pregame != null && pregame.IsOpen)
            {
                customRig?.SetPreviewEnabled(false);
                pregame.Draw(safe, scale);
                return;
            }
            if (modeInfo != null && modeInfo.IsOpen)
            {
                customRig?.SetPreviewEnabled(false);
                modeInfo.Draw(safe, scale, EnterMode);
                return;
            }
            if (leaderboard != null && leaderboard.IsOpen)
            {
                customRig?.SetPreviewEnabled(false);
                leaderboard.Draw(safe, scale);
                return;
            }
            if (CurrentPage != Page.Main)
            {
                // Dark esports backdrop so sub-pages never float over bright raw daylight court
                WebParityHudRenderer.FillRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.016f, 0.024f, 0.043f, 0.84f));
            }
            switch (CurrentPage)
            {
                case Page.Main: DrawMain(safe, scale); break;
                case Page.Difficulty: DrawDifficulty(safe, scale); break;
                case Page.RackRushSubMode: DrawRackRushSubMode(safe, scale); break;
                case Page.Locker: DrawLocker(safe, scale); break;
                case Page.Custom: DrawCustom(safe, scale); break;
                case Page.Gear: DrawGear(safe, scale); break;
                case Page.Venues: DrawVenues(safe, scale); break;
            }
        }

        private static Texture2D logoTexture;
        private static bool logoResolved;

        private static Texture2D LogoTexture()
        {
            if (logoResolved) return logoTexture;
            logoResolved = true;
            logoTexture = Resources.Load<Texture2D>("AiBA/UI/aiba-percent-battle-logo-v3");
            return logoTexture;
        }

        private void DrawMain(Rect safe, float scale)
        {
            var audioHaptics = FindFirstObjectByType<TrainingGymAudioHaptics>();
            var coverVideo = FindFirstObjectByType<MenuCoverVideoPlayer>();
            WebExactMainMenuDrawer.Draw(
                safe,
                scale,
                coverVideo != null ? coverVideo.StaticCoverTexture : null,
                coverVideo != null ? coverVideo.CurrentTexture : null,
                coverVideo != null ? coverVideo.VideoFadeAlpha : 0f,
                EnterMode,
                key => modeInfo?.Open(key),
                () => leaderboard?.Open(),
                () => audioHaptics?.ToggleMute(),
                audioHaptics != null && audioHaptics.IsMuted,
                AiBALocalization.ToggleLanguage,
                () => CurrentPage = Page.Venues,
                () => CurrentPage = Page.Locker);
        }

        private void DrawQuickTile(Rect rect, float scale, string eyebrow, string name, string sub, GameModeKind mode, string infoKey)
        {
            DrawSharpWebPanel(rect);
            GUI.Label(new Rect(rect.x + 10f * scale, rect.y + 10f * scale, rect.width - 20f * scale, 18f * scale),
                eyebrow, Label(scale * 0.68f, new Color(0.68f, 0.78f, 0.94f), FontStyle.Bold));
            GUI.Label(new Rect(rect.x + 10f * scale, rect.y + 28f * scale, rect.width - 20f * scale, 26f * scale),
                name, Label(scale * 0.98f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(rect.x + 10f * scale, rect.y + 54f * scale, rect.width - 20f * scale, 22f * scale),
                sub, Label(scale * 0.74f, new Color(0.7f, 0.76f, 0.88f)));
            var infoRect = new Rect(rect.xMax - 32f * scale, rect.y + 7f * scale, 24f * scale, 24f * scale);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                if (Event.current.mousePosition.y <= infoRect.yMax && infoRect.Contains(Event.current.mousePosition))
                    modeInfo?.Open(infoKey);
                else
                    EnterMode(mode);
            }
            modeInfo?.DrawBadge(infoRect, scale);
        }

        private void DrawDifficulty(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = DrawPageHeader(safe, scale, L("选择难度", "DIFFICULTY"), ModeTitle(driver != null ? driver.SelectedMode : GameModeKind.RackRushClassic));

            var rows = new (ShotDifficulty kind, string zh, string en, string zhDesc, string enDesc)[]
            {
                (ShotDifficulty.Easy, "新秀", "ROOKIE", "甜区超大 · 前 70% 显示投篮条", "Wide sweet zone · meter for the first 70%"),
                (ShotDifficulty.Normal, "全明星", "ALL-STAR", "甜区收窄 · 第 2 个球架起隐藏投篮条", "Balanced zone · meter hides from rack 2"),
                (ShotDifficulty.Hard, "名人堂", "HALL OF FAME", "甜区极窄 · 第 2 架起盲投 · 更敏感", "Tight zone · blind from rack 2 · twitchy")
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var row = new Rect(x, y, w, 68f * scale);
                bool selected = difficulty == rows[i].kind;
                if (selected) GoldBorder(row, Gold, 2f * scale);
                DrawSharpWebPanel(row);
                GUI.Label(new Rect(row.x + 16f * scale, row.y + 8f * scale, w * 0.6f, 26f * scale),
                    L(rows[i].zh, rows[i].en), Label(scale * 1.15f, selected ? Gold : Color.white, FontStyle.Bold));
                GUI.Label(new Rect(row.x + 16f * scale, row.y + 35f * scale, w - 32f * scale, 24f * scale),
                    L(rows[i].zhDesc, rows[i].enDesc), Label(scale * 0.76f, new Color(0.72f, 0.79f, 0.9f)));
                if (GlassButton(new Rect(row.xMax - 80f * scale, row.y + 16f * scale, 66f * scale, 36f * scale),
                    selected ? "✓" : "SET", scale, primary: selected, active: !selected))
                    ApplyDifficulty(rows[i].kind);
                y += 76f * scale;
            }

            y += 6f * scale;

            // Player locker dock (web .playerSelectDock) + Gear Lab dock side by side
            float dockGap = 8f * scale;
            float playerDockW = w * 0.62f - dockGap * 0.5f;
            var playerDock = new Rect(x, y, playerDockW, 66f * scale);
            DrawSharpWebPanel(playerDock);
            var (jersey, name, _) = ActivePlayerSummary();
            GUI.Label(new Rect(playerDock.x + 10f * scale, playerDock.y + 8f * scale, 56f * scale, 50f * scale),
                jersey, Label(scale * 1.3f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(playerDock.x + 68f * scale, playerDock.y + 8f * scale, playerDock.width - 142f * scale, 20f * scale),
                "PLAYER LOCKER", Label(scale * 0.5f, new Color(0.66f, 0.76f, 0.92f), FontStyle.Bold));
            GUI.Label(new Rect(playerDock.x + 68f * scale, playerDock.y + 28f * scale, playerDock.width - 142f * scale, 24f * scale),
                name, Label(scale * 0.76f, Color.white, FontStyle.Bold));
            if (GlassButton(new Rect(playerDock.xMax - 68f * scale, playerDock.y + 16f * scale, 58f * scale, 34f * scale),
                L("更换 ›", "CHANGE ›"), scale * 0.86f))
                OpenLocker();

            var gearDock = new Rect(x + playerDockW + dockGap, y, w - playerDockW - dockGap, 66f * scale);
            DrawSharpWebPanel(gearDock);
            var gearItem = gear != null ? gear.ActiveItem : null;
            GUI.Label(new Rect(gearDock.x + 10f * scale, gearDock.y + 8f * scale, gearDock.width - 80f * scale, 18f * scale),
                "GEAR LAB", Label(scale * 0.64f, Mint, FontStyle.Bold));
            GUI.Label(new Rect(gearDock.x + 10f * scale, gearDock.y + 26f * scale, gearDock.width - 80f * scale, 22f * scale),
                gearItem.HasValue ? gearItem.Value.Name : L("未装备", "NO GEAR"), Label(scale * 0.86f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(gearDock.x + 10f * scale, gearDock.y + 47f * scale, gearDock.width - 80f * scale, 16f * scale),
                gearItem.HasValue ? gearItem.Value.Description : L("装备工坊 28 件", "28-piece workshop"),
                Label(scale * 0.6f, new Color(0.7f, 0.76f, 0.88f)));
            if (GlassButton(new Rect(gearDock.xMax - 66f * scale, gearDock.y + 16f * scale, 56f * scale, 34f * scale),
                L("更换 ›", "CHANGE ›"), scale * 0.8f))
                OpenGear();
            y += 74f * scale;

            var selectedMode = driver != null ? driver.SelectedMode : GameModeKind.RackRushClassic;
            if (pregame != null && pregame.Supports(selectedMode))
            {
                var rivalDock = new Rect(x, y, w, 66f * scale);
                pregame.DrawDock(rivalDock, scale, selectedMode, RosterSpecFor(roster != null ? roster.ActiveIndex : 0));
                y += 74f * scale;
            }

            // Court dock (web .sceneSelect)
            var courtDock = new Rect(x, y, w, 62f * scale);
            DrawSharpWebPanel(courtDock);
            var venue = venues != null ? venues.ActiveVenue : VenuePresetKind.Indoor;
            GUI.DrawTexture(new Rect(courtDock.x + 10f * scale, courtDock.y + 10f * scale, 70f * scale, 42f * scale),
                AiBAGlassUiKit.GetVenueThumbnail(venue), ScaleMode.StretchToFill);
            GUI.Label(new Rect(courtDock.x + 90f * scale, courtDock.y + 8f * scale, w - 180f * scale, 18f * scale),
                L("赛场 COURT", "COURT"), Label(scale * 0.66f, new Color(0.66f, 0.76f, 0.92f), FontStyle.Bold));
            GUI.Label(new Rect(courtDock.x + 90f * scale, courtDock.y + 26f * scale, w - 180f * scale, 26f * scale),
                venues != null ? VenueDisplayName(venues.ActiveVenue) : "NBA 球馆", Label(scale * 0.9f, Color.white, FontStyle.Bold));
            if (GlassButton(new Rect(courtDock.xMax - 78f * scale, courtDock.y + 14f * scale, 66f * scale, 34f * scale),
                L("更换 ›", "CHANGE ›"), scale * 0.9f))
                OpenVenues();
            y += 70f * scale;

            bool isRackRush = selectedMode == GameModeKind.RackRushClassic || selectedMode == GameModeKind.RackRushSpeed100;
            float startH = 56f * scale;
            var startRect = new Rect(x, Mathf.Min(y + 8f * scale, safe.yMax - startH - 18f * scale), w, startH);
            string diffPrimaryLabel = isRackRush
                ? L("选择投篮机玩法 »", "CHOOSE SUB-MODE »")
                : StartLabel();
            if (GlassButton(startRect, diffPrimaryLabel, scale, primary: true))
            {
                if (isRackRush)
                {
                    if (driver != null && driver.Session != null)
                        selectedRackRushSpot = Mathf.Clamp(driver.Session.PreferredRackSpot, 0, 4);
                    CurrentPage = Page.RackRushSubMode;
                    return;
                }
                var spec = RosterSpecFor(roster != null ? roster.ActiveIndex : 0);
                if (pregame != null && pregame.Supports(selectedMode))
                {
                    pregame.OpenIntro(selectedMode, spec,
                        () => { NotifyGameStarted(); startGame?.Invoke(); },
                        () =>
                        {
                            NotifyGameStarted();
                            driver?.SelectMode(GameModeKind.FreePractice);
                            startGame?.Invoke();
                        });
                }
                else
                {
                    NotifyGameStarted();
                    startGame?.Invoke();
                }
            }
        }

        /// <summary>
        /// U-MODE-01 · 1:1 port of Web src/modes/rack-rush.js:253-275 showRackRushIntro()
        /// and styles.css:479-494, 523 (.rushSpots 5-column + mobile stacked .rushModeGrid).
        /// </summary>
        private void DrawRackRushSubMode(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = DrawPageHeader(safe, scale, "RACK RUSH",
                L($"投篮机挑战 · {DifficultyDisplayName()}", $"RACK RUSH · {DifficultyDisplayName()}"));

            // Player summary card (src/modes/rack-rush.js:260)
            var (jersey, name, shotProfile) = ActivePlayerSummary();
            var playerCard = new Rect(x, y, w, 58f * scale);
            DrawSharpWebPanel(playerCard);
            GUI.Label(new Rect(playerCard.x + 14f * scale, playerCard.y + 8f * scale, w - 28f * scale, 22f * scale),
                $"{name} {jersey}", Label(scale * 1.02f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(playerCard.x + 14f * scale, playerCard.y + 30f * scale, w - 28f * scale, 20f * scale),
                shotProfile, Label(scale * 0.72f, new Color(0.60f, 0.67f, 0.73f)));
            y += 68f * scale;

            // 5-spot selector (styles.css:479-487 .rushSpots)
            GUI.Label(new Rect(x, y, w, 18f * scale),
                L("选投篮点", "SELECT SPOT"), Label(scale * 0.8f, new Color(0.90f, 0.93f, 0.96f), FontStyle.Bold));
            y += 22f * scale;

            string[] zhSpots = { "左底角", "左45°", "弧顶", "右45°", "右底角" };
            string[] enSpots = { "L CORNER", "L WING", "TOP", "R WING", "R CORNER" };
            float spotGap = 5f * scale;
            float spotW = (w - spotGap * 4f) / 5f;
            float spotH = 38f * scale;
            for (int i = 0; i < 5; i++)
            {
                var r = new Rect(x + i * (spotW + spotGap), y, spotW, spotH);
                bool activeSpot = selectedRackRushSpot == i;
                Color bg = activeSpot
                    ? new Color(0.275f, 0.224f, 0.114f, 0.98f)  // #46391d
                    : new Color(0.106f, 0.133f, 0.180f, 0.96f); // #1b222e
                Color bd = activeSpot
                    ? new Color(1.000f, 0.824f, 0.247f, 1.00f)  // #ffd23f
                    : new Color(0.239f, 0.278f, 0.345f, 0.95f); // #3d4758
                Color tc = activeSpot
                    ? new Color(1.000f, 0.882f, 0.541f, 1.00f)  // #ffe18a
                    : new Color(0.820f, 0.875f, 0.925f, 1.00f); // #d1dfec
                WebParityHudRenderer.DrawBorderedBox(r, bg, bd, activeSpot ? 1.5f : 1f);
                GUI.Label(r, L(zhSpots[i], enSpots[i]), Label(scale * 0.72f, tc, FontStyle.Bold, TextAnchor.MiddleCenter));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    selectedRackRushSpot = i;
            }
            y += spotH + 14f * scale;

            // Mobile single-column .rushModeGrid (styles.css:488-494, 523)
            float cardH = 122f * scale;
            var classicCard = new Rect(x, y, w, cardH);
            DrawRackRushSubModeCard(
                classicCard,
                scale,
                new Color(1.000f, 0.824f, 0.247f, 1f), // #ffd23f
                "LEVEL RUN",
                L("闯关挑战", "LEVEL RUN"),
                L("普通 2 分，花球 3 分，逐关达标进入 FINAL RUSH。", "2 PTS reg, 3 PTS money ball. Clear targets to FINAL RUSH."),
                () => StartRackRushVariant(GameModeKind.RackRushClassic));
            y += cardH + 12f * scale;

            var speedCard = new Rect(x, y, w, cardH);
            DrawRackRushSubModeCard(
                speedCard,
                scale,
                Mint, // #7CFC6B
                "SPEED 100",
                L("百分竞速", "SPEED 100"),
                L("普通球 3 分，彩球 4 分，先冲到 100 分。", "3 PTS reg, 4 PTS money ball. Race to 100 points."),
                () => StartRackRushVariant(GameModeKind.RackRushSpeed100));
            y += cardH + 12f * scale;

            // UI-FINISH · 晋级线按当前难度取列（不再写死 normal 一列），真源为 Web src/config.js:10-16
            // RACK_RUSH_LEVELS[].targets{easy,normal,hard} = 18/20/22 → 26/30/34 → 36/42/48 → 48/56/64 → 62/72/80。
            GUI.Label(new Rect(x, y, w, 20f * scale),
                L($"闯关晋级线（{DifficultyDisplayName()}）· {LadderTargetList()}", $"TARGETS ({DifficultyDisplayName()}) · {LadderTargetList()}"),
                Label(scale * 0.68f, new Color(0.60f, 0.70f, 0.77f), FontStyle.Normal, TextAnchor.MiddleCenter));

            float backH = 44f * scale;
            if (GlassButton(new Rect(x, safe.yMax - backH - 16f * scale, w, backH), L("‹ 返回设置", "‹ BACK TO SETUP"), scale))
                CurrentPage = Page.Difficulty;
        }

        private void DrawRackRushSubModeCard(
            Rect rect, float scale, Color accent, string eyebrow, string title, string desc, Action onPick)
        {
            // Outer #000 border + #454e5c rim + #151922 background + 3px top accent bar
            WebParityHudRenderer.DrawBorderedBox(rect, new Color(0.082f, 0.098f, 0.133f, 0.98f), new Color(0.271f, 0.306f, 0.361f, 0.98f), 2f);
            WebParityHudRenderer.FillRect(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 3f * scale), accent);

            float lx = rect.x + 14f * scale;
            float lw = rect.width - 28f * scale;
            GUI.Label(new Rect(lx, rect.y + 12f * scale, lw, 16f * scale),
                eyebrow, Label(scale * 0.68f, new Color(0.467f, 0.906f, 1f), FontStyle.Bold));
            WebParityHudRenderer.DrawShadowLabel(new Rect(lx, rect.y + 30f * scale, lw, 30f * scale),
                title, Label(scale * 1.28f, accent, FontStyle.Bold), 1.8f * scale);
            GUI.Label(new Rect(lx, rect.y + 66f * scale, lw, 42f * scale),
                desc, Label(scale * 0.76f, new Color(0.788f, 0.847f, 0.906f), FontStyle.Normal, TextAnchor.UpperLeft, true));

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                onPick?.Invoke();
        }

        private void StartRackRushVariant(GameModeKind variant)
        {
            driver?.SetRackRushSpot(selectedRackRushSpot);
            driver?.SelectMode(variant);
            NotifyGameStarted();
            startGame?.Invoke();
        }

        private string DifficultyDisplayName() => difficulty switch
        {
            ShotDifficulty.Easy => L("新秀", "ROOKIE"),
            ShotDifficulty.Hard => L("名人堂", "HALL OF FAME"),
            _ => L("全明星", "ALL-STAR")
        };

        // UI-FINISH · 闯关晋级线真源（Web src/config.js:10-16 RACK_RUSH_LEVELS 前 5 档 targets）。
        // 列顺序 = easy / normal / hard，L1…L5 逐关对应，不写死单一难度。
        private static readonly int[][] RackRushLadder =
        {
            new[] { 18, 20, 22 },
            new[] { 26, 30, 34 },
            new[] { 36, 42, 48 },
            new[] { 48, 56, 64 },
            new[] { 62, 72, 80 }
        };

        private int LadderColumn() => difficulty switch
        {
            ShotDifficulty.Easy => 0,
            ShotDifficulty.Hard => 2,
            _ => 1
        };

        private string LadderTargetList()
        {
            int col = LadderColumn();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < RackRushLadder.Length; i++)
            {
                if (i > 0) sb.Append(" · ");
                sb.Append('L').Append(i + 1).Append(' ').Append(RackRushLadder[i][col]);
            }
            return sb.ToString();
        }

        private void DrawLocker(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = DrawPageHeader(safe, scale, L("赛前更衣室", "PLAYER LOCKER"),
                L("横划挑选阵容，确认后本局使用该球员。", "Pick your starter. Confirmed player dresses for the run."));

            var current = roster != null ? roster.ActiveIndex : 0;
            var spec = RosterSpecFor(current);
            var stage = new Rect(x, y, w, 74f * scale);
            DrawSharpWebPanel(stage);
            GUI.DrawTexture(new Rect(stage.x + 12f * scale, stage.y + 12f * scale, 50f * scale, 50f * scale),
                SwatchTexture(spec.PrimaryHex, spec.SecondaryHex));
            GUI.Label(new Rect(stage.x + 74f * scale, stage.y + 8f * scale, w - 150f * scale, 24f * scale),
                $"#{spec.JerseyNumber}  {spec.DisplayName}", Label(scale * 1.0f, Color.white, FontStyle.Bold));
            GUI.Label(new Rect(stage.x + 74f * scale, stage.y + 30f * scale, w - 150f * scale, 20f * scale),
                $"{Stars(spec.Rating)}  {spec.Rating} OVR", Label(scale * 0.78f, Gold, FontStyle.Bold));
            GUI.Label(new Rect(stage.x + 74f * scale, stage.y + 50f * scale, w - 150f * scale, 18f * scale),
                ShotProfileLine(spec), Label(scale * 0.7f, new Color(0.72f, 0.79f, 0.9f)));
            GUI.Label(new Rect(stage.xMax - 64f * scale, stage.y + 12f * scale, 52f * scale, 50f * scale),
                L("当前", "NOW"), Label(scale * 0.8f, Mint, FontStyle.Bold, TextAnchor.MiddleCenter));

            y += 84f * scale;

            // Custom player workshop entry (web .customLockerCard)
            var customDock = new Rect(x, y, w, 56f * scale);
            DrawSharpWebPanel(customDock);
            GUI.Label(new Rect(customDock.x + 12f * scale, customDock.y + 7f * scale, w - 120f * scale, 20f * scale),
                L("自建球员工坊", "CUSTOM PLAYER BUILDER"), Label(scale * 0.86f, Mint, FontStyle.Bold));
            GUI.Label(new Rect(customDock.x + 12f * scale, customDock.y + 28f * scale, w - 120f * scale, 20f * scale),
                customRig != null ? customRig.Summary : L("未创建", "NOT CREATED"),
                Label(scale * 0.68f, new Color(0.72f, 0.79f, 0.9f)));
            if (GlassButton(new Rect(customDock.xMax - 96f * scale, customDock.y + 11f * scale, 84f * scale, 34f * scale),
                L("进入 ›", "OPEN ›"), scale * 0.8f))
                OpenCustom();
            y += 66f * scale;
            float confirmH = 52f * scale;
            float scrollH = safe.yMax - y - confirmH - 24f * scale;

            var rosterEntries = PlayerRosterSwitcher.Wave1Roster;
            int cols = 2;
            float gap = 8f * scale;
            float cellW = (w - gap) / cols;
            float cellH = 92f * scale;
            int rows = Mathf.CeilToInt(rosterEntries.Length / (float)cols);
            var view = new Rect(x, y, w, scrollH);
            lockerScroll = GUI.BeginScrollView(view, lockerScroll, new Rect(0, 0, w - 18f * scale, rows * (cellH + gap)));
            for (int i = 0; i < rosterEntries.Length; i++)
            {
                int r = i / cols, c = i % cols;
                var cell = new Rect(c * (cellW + gap), r * (cellH + gap), cellW, cellH);
                bool selected = i == current;
                if (selected) GoldBorder(cell, Gold, 2f * scale);
                DrawSharpWebPanel(cell);
                var entrySpec = RosterSpecFor(i);
                GUI.DrawTexture(new Rect(cell.x + 8f * scale, cell.y + 8f * scale, 34f * scale, 34f * scale),
                    SwatchTexture(entrySpec.PrimaryHex, entrySpec.SecondaryHex));
                GUI.Label(new Rect(cell.x + 48f * scale, cell.y + 8f * scale, cell.width - 56f * scale, 22f * scale),
                    $"#{entrySpec.JerseyNumber}", Label(scale * 0.9f, Gold, FontStyle.Bold));
                GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 46f * scale, cell.width - 16f * scale, 22f * scale),
                    rosterEntries[i].DisplayName, Label(scale * 0.72f, Color.white, FontStyle.Bold));
                GUI.Label(new Rect(cell.x + 8f * scale, cell.y + 67f * scale, cell.width - 16f * scale, 18f * scale),
                    $"{Stars(entrySpec.Rating)} {entrySpec.ShotProfile.Label}", Label(scale * 0.64f, new Color(0.72f, 0.79f, 0.9f)));
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                    roster?.SelectPlayer(i);
            }
            GUI.EndScrollView();

            if (GlassButton(new Rect(x, safe.yMax - confirmH - 12f * scale, w, confirmH),
                L("确认上场 ›", "CONFIRM STARTER ›"), scale, primary: true))
                ConfirmStarter();
        }

        private void DrawCustom(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float top = safe.y + 66f * scale;
            if (GlassButton(new Rect(x, top, 54f * scale, 34f * scale), "‹", scale * 1.2f))
            {
                CurrentPage = Page.Locker;
                return;
            }
            GUI.Label(new Rect(x + 64f * scale, top - 2f * scale, w - 64f * scale, 24f * scale),
                L("自建球员工坊", "CUSTOM PLAYER BUILDER"), Label(scale * 1.35f, Gold, FontStyle.Bold));
            GUI.Label(new Rect(x + 64f * scale, top + 20f * scale, w - 64f * scale, 20f * scale),
                L("拖动旋转 360° · 点击即换装 · 自动保存到本机", "Drag to orbit · tap to dress · auto-saved locally"),
                Label(scale * 0.72f, new Color(0.74f, 0.8f, 0.9f)));
            float y = top + 50f * scale;
            if (customRig == null) return;

            float previewH = 330f * scale;
            var previewCard = new Rect(x, y, w, previewH);
            DrawSharpWebPanel(previewCard);
            float imgH = previewH - 16f * scale;
            float imgW = imgH * (640f / 760f);
            var img = new Rect(previewCard.x + 8f * scale, previewCard.y + 8f * scale, imgW, imgH);
            customRig.HandleDrag(img);
            if (customRig.PreviewTexture != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(img, customRig.PreviewTexture, ScaleMode.ScaleToFit, false);
            GoldBorder(img, new Color(0.49f, 0.99f, 0.42f, 0.25f), 1f * scale);

            var plate = new Rect(img.x + 8f * scale, img.y + 8f * scale, 62f * scale, 32f * scale);
            PhoneAccent(plate, new Color(0.04f, 0.07f, 0.11f, 0.82f));
            GUI.Label(plate, "#" + customRig.Number, Label(scale * 0.9f, Gold, FontStyle.Bold, TextAnchor.MiddleCenter));
            if (GlassButton(new Rect(img.xMax - 78f * scale, img.y + 8f * scale, 70f * scale, 28f * scale),
                L("复位", "RESET"), scale * 0.68f))
                customRig.ResetView();
            GUI.Label(new Rect(img.x, img.yMax - 24f * scale, img.width, 18f * scale),
                L("拖动旋转 · 双击复位", "DRAG · DOUBLE-TAP RESET"),
                Label(scale * 0.62f, new Color(0.66f, 0.74f, 0.86f), FontStyle.Normal, TextAnchor.MiddleCenter));

            var profile = customRig.ShotProfile;
            float statsX = img.xMax + 12f * scale;
            float statsW = previewCard.xMax - 10f * scale - statsX;
            float sy = previewCard.y + 12f * scale;
            StatBar(new Rect(statsX, sy, statsW, 44f * scale), scale, L("投速", "SPEED"), profile.Speed * 100f, profile.Label);
            StatBar(new Rect(statsX, sy + 46f * scale, statsW, 44f * scale), scale, L("准星", "AIM"), profile.Window * 100f, L("甜区窗口", "Sweet zone"));
            StatBar(new Rect(statsX, sy + 92f * scale, statsW, 44f * scale), scale, L("弧线", "ARC"), profile.Arc * 100f, profile.ArcLabel);
            StatBar(new Rect(statsX, sy + 138f * scale, statsW, 44f * scale), scale, L("总评", "OVR"), customRig.Rating, customRig.DisplayName);
            GUI.Label(new Rect(statsX, sy + 190f * scale, statsW, 56f * scale),
                $"{L("模板", "STYLE")} {StyleName()}\n{L("上衣", "TOP")} {TopName()}\n{L("头部", "HEAD")} {HeadName()}",
                Label(scale * 0.68f, new Color(0.72f, 0.79f, 0.9f)));
            y += previewH + 10f * scale;

            float actionsH = 52f * scale;
            float scrollBottom = safe.yMax - actionsH - 30f * scale;
            float formH = CustomFormHeight(w, scale);
            var view = new Rect(x, y, w, Mathf.Max(80f * scale, scrollBottom - y));
            customScroll = GUI.BeginScrollView(view, customScroll, new Rect(0f, 0f, w - 18f * scale, formH));
            float cy = 0f;
            float fieldH = 40f * scale;
            var nameRect = new Rect(0f, cy, (w - 18f * scale) * 0.52f, fieldH);
            var numRect = new Rect(nameRect.xMax + 8f * scale, cy, (w - 18f * scale) - nameRect.width - 8f * scale, fieldH);
            GUI.Label(new Rect(nameRect.x, nameRect.y, nameRect.width, 16f * scale),
                L("昵称", "NICKNAME"), Label(scale * 0.64f, Gold, FontStyle.Bold));
            GUI.Label(new Rect(numRect.x, numRect.y, numRect.width, 16f * scale),
                L("号码", "NUMBER"), Label(scale * 0.64f, Gold, FontStyle.Bold));
            var input = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.RoundToInt(14f * scale),
                alignment = TextAnchor.MiddleCenter
            };
            string editedName = GUI.TextField(new Rect(nameRect.x, nameRect.y + 18f * scale, nameRect.width, 24f * scale),
                customRig.DisplayName, 10, input);
            if (editedName != customRig.DisplayName) customRig.SetName(editedName);
            float stepW = 30f * scale;
            var numberField = new Rect(numRect.x + stepW + 4f * scale, numRect.y + 18f * scale, numRect.width - stepW * 2f - 8f * scale, 24f * scale);
            if (GlassButton(new Rect(numRect.x, numRect.y + 18f * scale, stepW, 24f * scale), "−", scale * 0.9f))
                customRig.StepNumber(-1);
            string editedNum = GUI.TextField(numberField, customRig.Number, 2, input);
            if (editedNum != customRig.Number) customRig.SetNumber(editedNum);
            if (GlassButton(new Rect(numRect.xMax - stepW, numRect.y + 18f * scale, stepW, 24f * scale), "+", scale * 0.9f))
                customRig.StepNumber(1);
            cy += fieldH + 10f * scale;

            var model = customRig.State;
            cy = CustomGroup(cy, w - 18f * scale, scale, L("球衣配色", "JERSEY COLOR"), AiBALocker3DPreviewRig.Jerseys.Length, 4, 50f,
                (cell, i) =>
                {
                    var jersey = AiBALocker3DPreviewRig.Jerseys[i];
                    if (CustomChip(cell, jersey.Name, "", jersey.A, jersey.B, model.jersey == jersey.Id, scale))
                        customRig.Pick("jersey", jersey.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("上衣款式", "TOP STYLE"), AiBALocker3DPreviewRig.Tops.Length, 3, 58f,
                (cell, i) =>
                {
                    var top = AiBALocker3DPreviewRig.Tops[i];
                    if (CustomChip(cell, top.Name, top.Copy, 0, 0, model.top == top.Id, scale))
                        customRig.Pick("top", top.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("投篮模板", "SHOT TEMPLATE"), AiBALocker3DPreviewRig.Styles.Length, 2, 58f,
                (cell, i) =>
                {
                    var style = AiBALocker3DPreviewRig.Styles[i];
                    string sub = $"{style.Copy} · {L("速", "SPD")}{Mathf.RoundToInt(style.Speed * 100f)} / {L("准", "AIM")}{Mathf.RoundToInt(style.Window * 100f)}";
                    if (CustomChip(cell, $"{style.Tag} {style.Name}", sub, 0, 0, model.style == style.Id, scale))
                        customRig.Pick("style", style.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("头部造型", "HEAD LOOK"), AiBALocker3DPreviewRig.Heads.Length, 2, 58f,
                (cell, i) =>
                {
                    var head = AiBALocker3DPreviewRig.Heads[i];
                    if (CustomChip(cell, $"{head.Tag} {head.Name}", head.Copy, 0, 0, model.head == head.Id, scale))
                        customRig.Pick("head", head.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("肤色", "SKIN TONE"), AiBALocker3DPreviewRig.Skins.Length, 4, 46f,
                (cell, i) =>
                {
                    var skin = AiBALocker3DPreviewRig.Skins[i];
                    if (CustomChip(cell, skin.Name, "", skin.Color, 0, model.skin == skin.Id, scale))
                        customRig.Pick("skin", skin.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("发型", "HAIR"), AiBALocker3DPreviewRig.Hairs.Length, 4, 44f,
                (cell, i) =>
                {
                    var hair = AiBALocker3DPreviewRig.Hairs[i];
                    if (CustomChip(cell, hair.Name, "", 0, 0, model.hair == hair.Id, scale))
                        customRig.Pick("hair", hair.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("发色", "HAIR COLOR"), AiBALocker3DPreviewRig.HairColors.Length, 4, 46f,
                (cell, i) =>
                {
                    var color = AiBALocker3DPreviewRig.HairColors[i];
                    if (CustomChip(cell, color.Name, "", color.Color, 0, model.hairColor == color.Id, scale))
                        customRig.Pick("hairColor", color.Id);
                });
            cy = CustomGroup(cy, w - 18f * scale, scale, L("球鞋配色", "SNEAKERS"), AiBALocker3DPreviewRig.Shoes.Length, 4, 46f,
                (cell, i) =>
                {
                    var shoe = AiBALocker3DPreviewRig.Shoes[i];
                    string shortName = shoe.Name.Split(' ')[0];
                    if (CustomChip(cell, shortName, "", shoe.PrimaryHex, shoe.SoleHex, model.shoe == i, scale))
                        customRig.PickShoe(i);
                });
            GUI.Label(new Rect(0f, cy, w - 18f * scale, 40f * scale),
                L("球鞋 / 护腕 / 头带的实战加成仍由「装备工坊」统一定义，工坊只改外观。",
                    "Gameplay bonuses still come from the Gear Lab; the workshop only changes looks."),
                Label(scale * 0.62f, new Color(0.62f, 0.7f, 0.82f), FontStyle.Normal, TextAnchor.UpperLeft, wrap: true));
            GUI.EndScrollView();

            float ay = safe.yMax - actionsH - 14f * scale;
            if (GlassButton(new Rect(x, ay, w * 0.44f, actionsH), L("保存外观", "SAVE LOOK"), scale, primary: true))
            {
                customRig.Save();
                customStatus = L("外观已保存", "LOOK SAVED");
                customStatusUntil = Time.unscaledTime + 2f;
            }
            if (GlassButton(new Rect(x + w * 0.45f, ay, w * 0.27f, actionsH), L("恢复默认", "RESET"), scale))
            {
                customRig.ResetAll();
                customScroll = Vector2.zero;
            }
            if (GlassButton(new Rect(x + w * 0.73f, ay, w * 0.27f, actionsH), L("返回", "BACK"), scale))
                CurrentPage = Page.Locker;
            if (!string.IsNullOrEmpty(customStatus) && Time.unscaledTime < customStatusUntil)
                GUI.Label(new Rect(x, ay - 26f * scale, w, 20f * scale), customStatus,
                    Label(scale * 0.76f, Mint, FontStyle.Bold, TextAnchor.MiddleCenter));
        }

        private string StyleName()
        {
            if (customRig == null) return "-";
            var id = customRig.State.style;
            foreach (var style in AiBALocker3DPreviewRig.Styles)
                if (style.Id == id) return style.Name;
            return "-";
        }

        private string TopName()
        {
            if (customRig == null) return "-";
            var id = customRig.State.top;
            foreach (var top in AiBALocker3DPreviewRig.Tops)
                if (top.Id == id) return top.Name;
            return "-";
        }

        private string HeadName()
        {
            if (customRig == null) return "-";
            var id = customRig.State.head;
            foreach (var head in AiBALocker3DPreviewRig.Heads)
                if (head.Id == id) return head.Name;
            return "-";
        }

        private float CustomFormHeight(float w, float scale)
        {
            float height = 50f * scale;
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Jerseys.Length, 4, 50f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Tops.Length, 3, 58f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Styles.Length, 2, 58f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Heads.Length, 2, 58f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Skins.Length, 4, 46f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Hairs.Length, 4, 44f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.HairColors.Length, 4, 46f);
            height += CustomGroupHeight(w, scale, AiBALocker3DPreviewRig.Shoes.Length, 4, 46f);
            return height + 46f * scale;
        }

        private static float CustomGroupHeight(float w, float scale, int count, int cols, float chipH)
        {
            int rows = Mathf.CeilToInt(count / (float)cols);
            return 24f * scale + rows * (chipH * scale + 8f * scale) + 8f * scale;
        }

        private float CustomGroup(float cy, float w, float scale, string title, int count, int cols, float chipH, Action<Rect, int> chip)
        {
            float gap = 8f * scale;
            GUI.Label(new Rect(0f, cy, w, 20f * scale), title, Label(scale * 0.8f, Gold, FontStyle.Bold));
            cy += 24f * scale;
            float cellW = (w - gap * (cols - 1)) / cols;
            for (int i = 0; i < count; i++)
            {
                int r = i / cols, c = i % cols;
                chip(new Rect(c * (cellW + gap), cy + r * (chipH * scale + gap), cellW, chipH * scale), i);
            }
            int rows = Mathf.CeilToInt(count / (float)cols);
            return cy + rows * (chipH * scale + gap) + 8f * scale;
        }

        private static bool CustomChip(Rect rect, string name, string sub, uint swatchA, uint swatchB, bool selected, float scale)
        {
            if (selected) GoldBorder(rect, Mint, 2f * scale);
            DrawSharpWebPanel(rect);
            float tx = rect.x + 8f * scale;
            if (swatchA != 0)
            {
                GUI.DrawTexture(new Rect(rect.x + 6f * scale, rect.y + 6f * scale, 16f * scale, rect.height - 12f * scale),
                    SwatchTexture(swatchA, swatchB == 0 ? swatchA : swatchB));
                tx = rect.x + 28f * scale;
            }
            GUI.Label(new Rect(tx, rect.y + 3f * scale, rect.xMax - tx - 6f * scale, 17f * scale),
                name, Label(scale * 0.66f, selected ? Gold : Color.white, FontStyle.Bold));
            if (!string.IsNullOrEmpty(sub))
                GUI.Label(new Rect(tx, rect.y + 21f * scale, rect.xMax - tx - 6f * scale, rect.height - 25f * scale),
                    sub, Label(scale * 0.58f, new Color(0.72f, 0.79f, 0.9f), FontStyle.Normal, TextAnchor.UpperLeft, true));
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void StatBar(Rect rect, float scale, string label, float value, string caption)
        {
            PhoneAccent(new Rect(rect.x, rect.y, 3f * scale, rect.height), new Color(0.49f, 0.99f, 0.42f, 0.9f));
            GUI.Label(new Rect(rect.x + 9f * scale, rect.y - 2f * scale, rect.width - 9f * scale, 16f * scale),
                label, Label(scale * 0.66f, new Color(0.74f, 0.8f, 0.9f), FontStyle.Bold));
            GUI.Label(new Rect(rect.x + 9f * scale, rect.y - 2f * scale, rect.width - 9f * scale, 16f * scale),
                Mathf.RoundToInt(value).ToString(), Label(scale * 0.66f, Gold, FontStyle.Bold, TextAnchor.MiddleRight));
            var track = new Rect(rect.x + 9f * scale, rect.y + 18f * scale, rect.width - 12f * scale, 5f * scale);
            PhoneAccent(track, new Color(1f, 1f, 1f, 0.1f));
            float fill = Mathf.Clamp01((value - 40f) / 100f);
            PhoneAccent(new Rect(track.x, track.y, track.width * fill, track.height), new Color(0.49f, 0.99f, 0.42f, 0.9f));
            GUI.Label(new Rect(rect.x + 9f * scale, rect.y + 23f * scale, rect.width - 9f * scale, 16f * scale),
                caption, Label(scale * 0.58f, new Color(0.72f, 0.79f, 0.9f)));
        }

        private void DrawGear(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = DrawPageHeader(safe, scale, L("装备工坊", "GEAR LAB"),
                L("自由穿搭组合 · 同时只有 1 件的核心加成生效，点「设为生效」切换。",
                    "Mix and match. Only one active item's core bonus applies."));

            var mods = gear != null ? gear.Mods() : GearModifiers.Neutral;
            var strip = new Rect(x, y, w, 66f * scale);
            DrawSharpWebPanel(strip);
            string active = gear != null && gear.HasActiveBonus ? gear.ActiveSummary() : L("未装备 · 无加成", "No gear · no bonus");
            GUI.Label(new Rect(strip.x + 12f * scale, strip.y + 6f * scale, strip.width - 24f * scale, 20f * scale),
                active, Label(scale * 0.84f, Gold, FontStyle.Bold));
            GUI.Label(new Rect(strip.x + 12f * scale, strip.y + 26f * scale, strip.width - 24f * scale, 20f * scale),
                ModsLine(mods, true), Label(scale * 0.7f, new Color(0.82f, 0.88f, 0.97f)));
            GUI.Label(new Rect(strip.x + 12f * scale, strip.y + 46f * scale, strip.width - 24f * scale, 18f * scale),
                ModsLine(mods, false), Label(scale * 0.62f, new Color(0.64f, 0.72f, 0.85f)));
            y += 76f * scale;

            float backH = 52f * scale;
            const float headH = 30f;
            const float cellH = 68f;
            float gap = 8f * scale;
            int cols = 2;
            float cellW = (w - gap - 18f * scale) / cols;

            float contentH = 0f;
            foreach (var slot in AiBAGearEquipController.Slots)
            {
                int rows = Mathf.CeilToInt(AiBAGearEquipController.ItemsFor(slot).Length / (float)cols);
                contentH += headH * scale + rows * (cellH * scale + gap) + 10f * scale;
            }
            contentH += 54f * scale;

            var view = new Rect(x, y, w, safe.yMax - y - backH - 24f * scale);
            gearScroll = GUI.BeginScrollView(view, gearScroll, new Rect(0f, 0f, w - 18f * scale, contentH));
            float cy = 0f;
            foreach (var slot in AiBAGearEquipController.Slots)
            {
                var items = AiBAGearEquipController.ItemsFor(slot);
                var head = new Rect(0f, cy, w - 18f * scale, headH * scale);
                var item = gear != null ? gear.ItemFor(slot) : null;
                GUI.Label(new Rect(head.x, head.y, head.width * 0.6f, head.height),
                    AiBAGearEquipController.DisplayName(slot),
                    Label(scale * 0.86f, Color.white, FontStyle.Bold));
                GUI.Label(new Rect(head.x + head.width * 0.6f, head.y, head.width * 0.4f, head.height),
                    item.HasValue ? item.Value.Name : L("未装备", "EMPTY"),
                    Label(scale * 0.7f, item.HasValue ? Mint : new Color(0.6f, 0.66f, 0.76f), FontStyle.Bold, TextAnchor.MiddleRight));
                cy += headH * scale + gap * 0.4f;

                for (int i = 0; i < items.Length; i++)
                {
                    int r = i / cols, c = i % cols;
                    var cell = new Rect(c * (cellW + gap), cy + r * (cellH * scale + gap), cellW, cellH * scale);
                    bool equipped = gear != null && gear.IsEquipped(slot, items[i].Id);
                    bool isActive = equipped && gear.ActiveSlot == slot && gear.HasActiveBonus;
                    if (equipped) GoldBorder(cell, isActive ? Mint : Gold, (isActive ? 2.5f : 1.5f) * scale);
                    DrawSharpWebPanel(cell);
                    GUI.DrawTexture(new Rect(cell.x + 6f * scale, cell.y + 6f * scale, 6f * scale, cell.height - 12f * scale),
                        SwatchTexture(items[i].ColorHex, items[i].ColorHex));
                    float stripW = equipped ? 52f * scale : 0f;
                    GUI.Label(new Rect(cell.x + 18f * scale, cell.y + 6f * scale, cell.width - 24f * scale - stripW, 22f * scale),
                        items[i].Name, Label(scale * 0.82f, equipped ? Gold : Color.white, FontStyle.Bold));
                    GUI.Label(new Rect(cell.x + 18f * scale, cell.y + 27f * scale, cell.width - 24f * scale - stripW, 34f * scale),
                        items[i].Description, Label(scale * 0.62f, new Color(0.72f, 0.79f, 0.9f), FontStyle.Normal,
                            TextAnchor.UpperLeft, wrap: true));
                    if (GUI.Button(new Rect(cell.x, cell.y, cell.width - stripW, cell.height), GUIContent.none, GUIStyle.none))
                    {
                        gear?.Equip(slot, items[i].Id);
                    }
                    if (equipped)
                    {
                        var setRect = new Rect(cell.xMax - 50f * scale, cell.y + (cell.height - 30f * scale) * 0.5f, 44f * scale, 30f * scale);
                        if (isActive)
                            GUI.Label(setRect, L("生效中", "LIVE"), Label(scale * 0.64f, Mint, FontStyle.Bold, TextAnchor.MiddleCenter));
                        else if (GlassButton(setRect, L("生效", "SET"), scale * 0.72f))
                            gear.SetActiveSlot(slot);
                    }
                }
                int rows = Mathf.CeilToInt(items.Length / (float)cols);
                cy += rows * (cellH * scale + gap) + 16f * scale;
            }

            GUI.Label(new Rect(0f, cy, w - 18f * scale, 46f * scale),
                L("精力 / 节能 / 回复三类加成在 Web 由精力系统驱动；Unity 精力引擎尚未移植，本轮仅记录并展示。",
                    "Stamina / cost / recovery bonuses need the web stamina engine; recorded and shown only for now."),
                Label(scale * 0.64f, new Color(0.62f, 0.7f, 0.82f), FontStyle.Normal, TextAnchor.UpperLeft, wrap: true));
            GUI.EndScrollView();

            if (GlassButton(new Rect(x, safe.yMax - backH - 12f * scale, w, backH), L("‹ 返回难度", "‹ BACK"), scale))
                CurrentPage = Page.Difficulty;
        }

        private static string ModsLine(GearModifiers mods, bool primaryLine)
        {
            string Pct(float value) => $"+{Mathf.RoundToInt(value * 100f)}%";
            if (primaryLine)
            {
                string speed = mods.Speed > 1.001f ? Pct(mods.Speed - 1f) : "—";
                string aim = mods.Aim > 1.001f ? Pct(mods.Aim - 1f) : (mods.Aim < 0.999f ? $"-{Mathf.RoundToInt((1f - mods.Aim) * 100f)}%" : "—");
                string clutch = mods.Clutch > 0.001f ? Pct(mods.Clutch) : "—";
                return $"{L("投速", "SPEED")} {speed}   ·   {L("准星", "AIM")} {aim}   ·   {L("关键", "CLUTCH")} {clutch}";
            }
            string stamina = mods.StaminaMax > 1.001f ? Pct(mods.StaminaMax - 1f) : "—";
            string cost = mods.Cost < 0.999f ? $"-{Mathf.RoundToInt((1f - mods.Cost) * 100f)}%" : "—";
            string recovery = mods.Recovery > 1.001f ? Pct(mods.Recovery - 1f) : "—";
            return $"{L("精力", "STAMINA")} {stamina}   ·   {L("节能", "COST")} {cost}   ·   {L("回复", "RECOVERY")} {recovery}";
        }

        private void DrawVenues(Rect safe, float scale)
        {
            float pad = 20f * scale;
            float x = safe.x + pad;
            float w = safe.width - pad * 2f;
            float y = DrawPageHeader(safe, scale, L("选择赛场", "SELECT COURT"),
                L("场景只改变环境与灯光，不改变投篮和计分。", "Environment and lighting only — no gameplay change."));

            var all = WebParityHudRenderer.FlagshipSevenVenues;
            int cols = 2;
            float gap = 10f * scale;
            float cellW = (w - gap * (cols - 1)) / cols;
            float cellH = 114f * scale;
            int rows = Mathf.CeilToInt(all.Length / (float)cols);
            float backH = 44f * scale;
            var view = new Rect(x, y, w, safe.yMax - y - backH - 18f * scale);
            venueScroll = GUI.BeginScrollView(view, venueScroll, new Rect(0, 0, w - 18f * scale, rows * (cellH + gap)));
            for (int i = 0; i < all.Length; i++)
            {
                int r = i / cols, c = i % cols;
                var cell = new Rect(c * (cellW + gap), r * (cellH + gap), cellW, cellH);
                var kind = all[i];
                bool selected = venues != null && venues.ActiveVenue == kind;
                DrawSharpWebPanel(cell);
                if (selected) GoldBorder(cell, Gold, 2f * scale);
                GUI.DrawTexture(new Rect(cell.x + 2f, cell.y + 2f, cell.width - 4f, cell.height - 42f * scale),
                    AiBAGlassUiKit.GetVenueThumbnail(kind), ScaleMode.ScaleAndCrop);
                GUI.Label(new Rect(cell.x + 6f * scale, cell.yMax - 40f * scale, cell.width - 12f * scale, 20f * scale),
                    WebParityHudRenderer.FlagshipVenueDisplayName(kind), Label(scale * 0.82f, selected ? Gold : Color.white, FontStyle.Bold, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(cell.x + 6f * scale, cell.yMax - 20f * scale, cell.width - 12f * scale, 18f * scale),
                    FlagshipVenueSubtitle(kind), Label(scale * 0.64f, new Color(0.72f, 0.78f, 0.86f), FontStyle.Normal, TextAnchor.MiddleLeft));
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                {
                    venues?.ApplyVenue(kind);
                    if (driver != null && driver.Session != null && venues != null)
                        driver.Session.SetPhysicsProfile(venues.GetActivePhysicsProfile());
                    CurrentPage = Page.Difficulty;
                    return;
                }
            }
            GUI.EndScrollView();

            if (GlassButton(new Rect(x, safe.yMax - backH - 12f * scale, w, backH), L("‹ 返回难度", "‹ BACK"), scale))
                CurrentPage = Page.Difficulty;
        }

        private static string FlagshipVenueSubtitle(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => "木地板、看台与球馆灯光",
            VenuePresetKind.Theater90s => "90s 转播胶片与暖琥珀穹顶",
            VenuePresetKind.LunarCrater => "1/6G 月尘、地球升起与日食",
            VenuePresetKind.FlowerCourt => "天山草甸、雷雨彩虹与日照金山",
            VenuePresetKind.WalkingCastle => "云海甲板、蒸汽与铁链篮网",
            VenuePresetKind.Rainforest => "树冠光束、瀑布水雾与萤火虫",
            VenuePresetKind.ChristmasEve => "雪松暖屋、西高地与彩灯树",
            _ => ""
        };

        private float DrawPageHeader(Rect safe, float scale, string title, string subtitle)
        {
            float pad = 20f * scale;
            float top = safe.y + 66f * scale;
            if (GlassButton(new Rect(safe.x + pad, top, 54f * scale, 34f * scale), "‹", scale * 1.2f))
                CurrentPage = Page.Main;
            GUI.Label(new Rect(safe.x + pad + 64f * scale, top - 2f * scale, safe.width - pad * 2f - 64f * scale, 24f * scale),
                title, Label(scale * 1.35f, Gold, FontStyle.Bold));
            GUI.Label(new Rect(safe.x + pad + 64f * scale, top + 20f * scale, safe.width - pad * 2f - 64f * scale, 20f * scale),
                subtitle, Label(scale * 0.75f, new Color(0.74f, 0.8f, 0.9f)));
            return top + 50f * scale;
        }

        private void EnterMode(GameModeKind mode)
        {
            driver?.SelectMode(mode);

            // M31-2 · Web main path is one tap: src/main-menu.js startMode() goes straight from the
            // mode tile into the loading overlay and the run. The Unity-only pit stops are off-path:
            // difficulty page (装备工坊 28%), RND random rival roll, and the MATCHUP pregame card.
            if (mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100)
            {
                // Rack Rush keeps its Web-mandated 5-spot picker (src/modes/rack-rush.js showRackRushIntro()).
                if (driver != null && driver.Session != null)
                    selectedRackRushSpot = Mathf.Clamp(driver.Session.PreferredRackSpot, 0, 4);
                CurrentPage = Page.RackRushSubMode;
                return;
            }

            pregame?.Close();
            CurrentPage = Page.Main;
            NotifyGameStarted();
            startGame?.Invoke();
        }

        private void ApplyDifficulty(ShotDifficulty value)
        {
            difficulty = value;
            PlayerPrefs.SetInt(DifficultyPrefKey, (int)value);
            driver?.SetDifficulty(value);
        }

        private (string jersey, string name, string role) ActivePlayerSummary()
        {
            int index = roster != null ? roster.ActiveIndex : 0;
            var spec = RosterSpecFor(index);
            return ($"#{spec.JerseyNumber}", spec.DisplayName, ShotProfileLine(spec));
        }

        private LegendRosterSpec RosterSpecFor(int index)
        {
            string id = index >= 0 && index < RosterCatalogIds.Length ? RosterCatalogIds[index] : "";
            if (!string.IsNullOrEmpty(id) && LegendRosterCatalog.TryGet(id, out var spec)) return spec;
            string display = roster != null && index >= 0 && index < PlayerRosterSwitcher.Wave1Roster.Length
                ? PlayerRosterSwitcher.Wave1Roster[index].DisplayName
                : "Bench";
            return new LegendRosterSpec("wave1-" + index, display, "Wave-1 avatar", 88, JerseyNumberFor(display, index), false, false, false,
                0x202832, 0x77e7ff, 0x202832, 0x8a5a3a, 0x14110f, 0xf4f4f0, 1.98f,
                new LegendShotProfile(1.0, 1.0, 1.0, L("标准出手", "Standard release")));
        }

        /// <summary>
        /// M31-3 · Web prints the jersey straight out of the roster row (src/config.js id "nvidia23" /
        /// name "23 号 · 老黄(NVIDIA)"), so "#23" must stay #23. The old Wave-1 fallback used the list
        /// index as the jersey, which relabelled Nvidia #23 as "#1". Parse the number out of the display
        /// name first and only fall back to the index when the name carries no number.
        /// </summary>
        private static int JerseyNumberFor(string display, int fallback)
        {
            if (!string.IsNullOrEmpty(display))
            {
                int hash = display.IndexOf('#');
                if (hash >= 0)
                {
                    int value = 0;
                    bool any = false;
                    for (int i = hash + 1; i < display.Length && char.IsDigit(display[i]); i++)
                    {
                        value = value * 10 + (display[i] - '0');
                        any = true;
                    }
                    if (any && value > 0) return value;
                }
            }
            return fallback;
        }

        private static string ShotProfileLine(LegendRosterSpec spec) =>
            $"{spec.ShotProfile.Label} · {L("甜区", "Sweet zone")} {Mathf.RoundToInt((float)spec.ShotProfile.Window * 100f)}%";

        private static string Stars(int rating)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(rating / 20f), 0, 5);
            return new string('★', filled).PadRight(5, '☆');
        }

        private string StartLabel()
        {
            var mode = driver != null ? driver.SelectedMode : GameModeKind.RackRushClassic;
            string name = mode switch
            {
                GameModeKind.RackRushSpeed100 => L("极速100分", "SPEED 100"),
                GameModeKind.PercentBattle => L("百分大战", "PERCENT BATTLE"),
                GameModeKind.ThreePointContest => L("三分大赛", "3PT CONTEST"),
                GameModeKind.FreePractice => L("自由练习", "PRACTICE"),
                GameModeKind.Panoramic => L("全景投篮", "PANORAMIC 360"),
                GameModeKind.LastShot => L("绝杀时刻", "LAST SHOT 5v5"),
                _ => L("投篮机挑战", "RACK RUSH")
            };
            return $"{L("开始", "START")} {name} »";
        }

        private static string ModeTitle(GameModeKind mode) => mode switch
        {
            GameModeKind.RackRushSpeed100 => "Speed 100",
            GameModeKind.PercentBattle => "Percent Battle",
            GameModeKind.ThreePointContest => "3PT Contest",
            GameModeKind.FreePractice => "Free Practice",
            GameModeKind.Panoramic => "Panoramic 360",
            GameModeKind.LastShot => "The Last Shot",
            _ => "Rack Rush Classic"
        };

        private static void PhoneAccent(Rect rect, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private static void GoldBorder(Rect rect, Color color, float thickness)
        {
            PhoneAccent(new Rect(rect.x, rect.y, rect.width, thickness), color);
            PhoneAccent(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            PhoneAccent(new Rect(rect.x, rect.y, thickness, rect.height), color);
            PhoneAccent(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static readonly System.Collections.Generic.Dictionary<uint, Texture2D> SwatchCache =
            new System.Collections.Generic.Dictionary<uint, Texture2D>();

        private static Texture2D SwatchTexture(uint primary, uint secondary)
        {
            uint key = (primary << 1) ^ secondary;
            if (SwatchCache.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(new[] { Hex(secondary), Hex(primary), Hex(primary), Hex(secondary) });
            tex.Apply(false);
            SwatchCache[key] = tex;
            return tex;
        }

        private static string VenueDisplayName(VenuePresetKind kind) =>
            Array.IndexOf(WebParityHudRenderer.FlagshipSevenVenues, kind) >= 0
                ? WebParityHudRenderer.FlagshipVenueDisplayName(kind)
                : kind.ToString();

        private static Color Hex(uint rgb) => new Color(
            ((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
