using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    internal static class PhoneMenu
    {
        // Size controls against the safe-area width, including Retina render resolutions.
        internal static float Scale(Rect safe) => Mathf.Min(safe.width / 390f, safe.height / 600f);
        internal static readonly Color Panel = new Color(0.055f, 0.085f, 0.12f, 0.97f);
        internal static readonly Color Gold = new Color(1f, 0.78f, 0.26f);
        internal static void Fill(Rect rect, Color tint)
        {
            var original = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = original;
        }
        internal static GUIStyle ButtonStyle(float scale) => new GUIStyle(GUI.skin.button)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.RoundToInt(17f * scale),
            fontStyle = FontStyle.Bold
        };
        internal static bool Button(Rect area, string label, GUIStyle style, bool primary = false)
        {
            return AiBAGlassUiKit.DrawGlassButton(area, label, style.fontSize, primary: primary, active: false);
        }
    }

    /// <summary>
    /// G2 live TrainingGym HUD, Start menu, Pause modal, and Result page wired to
    /// TrainingGymRackRushDriver (Indoor Top-of-Key Classic).
    /// </summary>
    public sealed class TrainingGymHudPlaceholder : MonoBehaviour
    {
        [SerializeField] private TrainingGymCameraRig cameraRig;
        [SerializeField] private RackRushScenePresenter presenter;
        [SerializeField] private RackRushCommandAdapter commandAdapter;
        [SerializeField] private TrainingGymRackRushDriver liveDriver;
        [SerializeField] private BallRackStockVisual rackStockVisual;
        private VisionGuideController visionGuide;
        private BootShotIntroController bootShotIntro;
        private MenuCoverVideoPlayer coverVideo;
        private TrainingGymLiveReplayBridge replayBridge;
        private IndoorArenaAtmosphere arenaAtmosphere;
        private TrainingGymAudioHaptics audioHaptics;
        private AiBAVenueAudioEngineV3 audioV3;
        private AiBAIosHapticsEngine hapticsEngine;
        private PercentBattleOpponentVisualController battleOpponent;
        private PracticeWarmupFlowController warmupFlow;
        private PanoramicCallForBallController panoramicCall;
        private VenuePresetManager venueManager;
        private PlayerRosterSwitcher rosterSwitcher;
        private LastShotLiveController lastShotController;
        private AiBAReplayCinemaHud replayCinema;
        private AiBAFormalMenuController formalMenu;
        private AiBAPausePanelController pausePanel;
        /// <summary>Web「自定义视角调镜」的 iOS 等价编辑器（拖动 360° / 俯仰 / 捏合缩放）。</summary>
        private AiBACustomCameraEditor customCameraEditor;
        private AiBAModeInfoAndOnboardUI onboard;
        private AiBAPregameShowController pregameShow;
        private RackRushSession subscribedHintSession;
        private float panoSimAngleDeg;
        private Texture2D sharePosterTex;
        private ShareCardPosterGenerator.ShareCardData sharePosterData;
        private string shareSavedPath;
        private bool sharePreviewOpen;

        private void EnsureLastShotController()
        {
            if (lastShotController == null)
            {
                lastShotController = FindFirstObjectByType<LastShotLiveController>() ?? gameObject.AddComponent<LastShotLiveController>();
                lastShotController.BindRunCycle = MotionPackLibrary.BindRunCycle;
            }
        }

        private void Awake()
        {
            Debug.developerConsoleVisible = false;
            if (cameraRig == null) cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (presenter == null) presenter = FindFirstObjectByType<RackRushScenePresenter>();
            if (commandAdapter == null) commandAdapter = FindFirstObjectByType<RackRushCommandAdapter>();
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (rackStockVisual == null) rackStockVisual = FindFirstObjectByType<BallRackStockVisual>();
            visionGuide = GetComponent<VisionGuideController>() ?? gameObject.AddComponent<VisionGuideController>();
            replayBridge = GetComponent<TrainingGymLiveReplayBridge>() ?? gameObject.AddComponent<TrainingGymLiveReplayBridge>();
            replayBridge.Initialize(liveDriver, visionGuide);
            arenaAtmosphere = FindFirstObjectByType<IndoorArenaAtmosphere>() ?? gameObject.AddComponent<IndoorArenaAtmosphere>();
            audioHaptics = FindFirstObjectByType<TrainingGymAudioHaptics>() ?? gameObject.AddComponent<TrainingGymAudioHaptics>();
            audioV3 = FindFirstObjectByType<AiBAVenueAudioEngineV3>() ?? gameObject.AddComponent<AiBAVenueAudioEngineV3>();
            hapticsEngine = FindFirstObjectByType<AiBAIosHapticsEngine>() ?? gameObject.AddComponent<AiBAIosHapticsEngine>();
            battleOpponent = FindFirstObjectByType<PercentBattleOpponentVisualController>() ?? gameObject.AddComponent<PercentBattleOpponentVisualController>();
            warmupFlow = FindFirstObjectByType<PracticeWarmupFlowController>() ?? gameObject.AddComponent<PracticeWarmupFlowController>();
            panoramicCall = FindFirstObjectByType<PanoramicCallForBallController>() ?? gameObject.AddComponent<PanoramicCallForBallController>();
            venueManager = FindFirstObjectByType<VenuePresetManager>() ?? gameObject.AddComponent<VenuePresetManager>();
            rosterSwitcher = FindFirstObjectByType<PlayerRosterSwitcher>() ?? gameObject.AddComponent<PlayerRosterSwitcher>();
            formalMenu = GetComponent<AiBAFormalMenuController>() ?? gameObject.AddComponent<AiBAFormalMenuController>();
            pausePanel = AiBAPausePanelController.Ensure(gameObject);
            onboard = AiBAModeInfoAndOnboardUI.Ensure(gameObject);
            pregameShow = FindFirstObjectByType<AiBAPregameShowController>() ?? gameObject.AddComponent<AiBAPregameShowController>();
            if (FindFirstObjectByType<FirstPersonArmsRigController>() == null)
                gameObject.AddComponent<FirstPersonArmsRigController>();
            if (FindFirstObjectByType<MotionPackPlaybackDriver>() == null)
                gameObject.AddComponent<MotionPackPlaybackDriver>();
            if (FindFirstObjectByType<TrainingGymSpotSynchronizer>() == null)
                gameObject.AddComponent<TrainingGymSpotSynchronizer>();
            bootShotIntro = GetComponent<BootShotIntroController>() ?? gameObject.AddComponent<BootShotIntroController>();
            coverVideo = GetComponent<MenuCoverVideoPlayer>() ?? gameObject.AddComponent<MenuCoverVideoPlayer>();
            formalMenu.Bind(liveDriver, venueManager, rosterSwitcher, StartSelectedMode, RetryPendingSync);
            BasketballFactory.UpgradeSceneBalls();
        }

        private void OnGUI()
        {
            if (Debug.developerConsoleVisible) Debug.developerConsoleVisible = false;
            Font cjk = WebParityHudRenderer.GetCjkFont();
            if (cjk != null && GUI.skin.font != cjk) GUI.skin.font = cjk;
            if (bootShotIntro != null && bootShotIntro.IsRunning) return;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(
                safe.x,
                Screen.height - (safe.y + safe.height),
                safe.width,
                safe.height
            );

            float pad = safeGui.width * 0.035f;
            float scale = PhoneMenu.Scale(safeGui);

            // 调镜进行中：独占全屏（等价 Web customCameraEditorSurface 覆盖层），其余 HUD 不绘制也不吃触摸。
            if (customCameraEditor != null && customCameraEditor.IsOpen)
            {
                customCameraEditor.Draw(safeGui, scale);
                return;
            }

            var headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15 * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            var timerStyle = new GUIStyle(headerStyle)
            {
                fontSize = Mathf.RoundToInt(24 * scale),
                alignment = TextAnchor.UpperCenter,
                normal = { textColor = new Color(1f, 0.82f, 0.25f) }
            };
            var subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15 * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f) }
            };
            var btnStyle = PhoneMenu.ButtonStyle(scale);

            var session = liveDriver != null ? liveDriver.Session : null;
            EnsureHintSessionSubscription(session);
            bool inMenu = liveDriver == null || liveDriver.IsInMenu;
            bool isResult = liveDriver != null && liveDriver.IsResultVisible;
            bool isPaused = liveDriver != null && !inMenu && !isResult && liveDriver.IsGameplayPaused;
            audioV3?.SetPausedDuck(isPaused);

            int level = session != null && !inMenu ? session.Current.level : 1;
            int totalScore = session != null && !inMenu ? session.Current.totalScore : 0;
            int levelScore = session != null && !inMenu ? session.LevelScore : 0;
            int levelTarget = session != null && !inMenu && session.LevelTarget > 0 ? session.LevelTarget : 20;
            GameModeKind activeMode = session != null ? session.Mode : GameModeKind.RackRushClassic;
            if (lastShotController == null && activeMode == GameModeKind.LastShot)
                lastShotController = FindFirstObjectByType<LastShotLiveController>();
            bool replaying = isResult && activeMode == GameModeKind.LastShot && lastShotController != null && lastShotController.IsReplaying;
            if (replayCinema == null) replayCinema = AiBAReplayCinemaHud.Ensure(gameObject);
            replayCinema.SetShowing(replaying, AiBAReplayCinemaHud.DefaultCameraLabel);
            if (replayCinema.Draw(safeGui, scale, () => lastShotController?.StopReplay()) || replaying)
                return;
            float timerSec = session != null && !inMenu
                ? ((activeMode == GameModeKind.RackRushSpeed100 || activeMode == GameModeKind.PercentBattle) ? session.ElapsedTicks / 60f : session.Current.remainingTicks / 60f)
                : 30.0f;
            RackRushPhase phase = session != null && !inMenu ? session.Current.phase : RackRushPhase.Ready;

            bool inPregameShow = pregameShow != null && pregameShow.Phase != AiBAPregameShowController.PregamePhase.Idle;
            bool coaching = !inMenu && !isPaused && !isResult && session != null && !inPregameShow;
            if (coaching)
            {
                bool coachingCharging = activeMode == GameModeKind.LastShot && lastShotController != null
                    ? lastShotController.IsCharging
                    : phase == RackRushPhase.Charging;
                bool coachingCanShoot = activeMode == GameModeKind.LastShot
                    ? lastShotController != null && lastShotController.Session != null &&
                      lastShotController.Session.Phase == LastShotPhase.CatchAndShoot
                    : session.CanShoot;
                onboard?.Tick(activeMode, true, coachingCanShoot, coachingCharging, session.Attempts);
            }
            else
            {
                onboard?.Tick(activeMode, false, false, false, 0);
            }

            bool motionSelected = visionGuide != null && visionGuide.Model.State != VisionSessionState.Off &&
                visionGuide.Model.State != VisionSessionState.TouchFallback && visionGuide.Model.State != VisionSessionState.PermissionDenied;
            // Top safe-area bar + #courtTools + #hudRack/#hudDots + #hudStreak + #hint (1:1 Web parity)
            float topY = safeGui.y + pad;
            if (!inMenu && !isPaused && !isResult)
            {
                string modeHeader = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => "百分竞速 · SPEED 100",
                    GameModeKind.PercentBattle => "百分大战 · BATTLE",
                    GameModeKind.ThreePointContest => $"三分大赛 · {session.ActiveSpotIndex + 1}/5",
                    GameModeKind.FreePractice => "自由练习 · PRACTICE",
                    GameModeKind.Panoramic => $"全景投篮 · {session.Panoramic.CurrentAngleDeg:+0;-0;0}°",
                    GameModeKind.LastShot => lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.ActiveChallengeTitle} · {lastShotController.HomeScore}:{lastShotController.AwayScore}"
                        : "绝杀时刻 · LAST SHOT",
                    _ => $"投篮机挑战 · 第 {level} 关"
                };
                string modeSub = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => $"目标 {levelTarget} 分 · 3/4 分球",
                    GameModeKind.PercentBattle => $"{session.ActiveSpotLabel} · {session.ActiveBattleSpotPoints} 分" + (session.SuperChanceOpen ? " · 10分开放!" : ""),
                    GameModeKind.ThreePointContest => $"{session.ActiveSpotLabel} · {session.Attempts}/25",
                    GameModeKind.FreePractice => $"{session.ActiveSpotLabel} · 连中 {session.CurrentStreak}",
                    GameModeKind.Panoramic => $"{session.ActiveSpotLabel} · 增益 {session.Panoramic.Gain:F1}x",
                    GameModeKind.LastShot => lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.Phase} · {lastShotController.RemainingClockSeconds:F2}s"
                        : "5v5 关键球绝杀",
                    _ => $"本关 {levelScore} / {levelTarget} 分"
                };
                string timerText = (activeMode == GameModeKind.FreePractice || activeMode == GameModeKind.Panoramic)
                    ? "FREE"
                    : (activeMode == GameModeKind.LastShot && lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.RemainingClockSeconds:F2}"
                        : $"{timerSec:F1}");
                bool timerLow = activeMode != GameModeKind.FreePractice && activeMode != GameModeKind.Panoramic &&
                    activeMode != GameModeKind.RackRushSpeed100 && activeMode != GameModeKind.PercentBattle && timerSec < 10f;
                bool isLastShotMode = activeMode == GameModeKind.LastShot && lastShotController != null;
                string scoreMainText = isLastShotMode
                    ? "5v5"
                    : activeMode == GameModeKind.FreePractice && session != null ? $"{session.Makes}/{session.Attempts}" : totalScore.ToString();
                string scoreSubText = isLastShotMode
                    ? (lastShotController.IsOfficialAttempt ? "正式战局" : "练习战局")
                    : activeMode == GameModeKind.FreePractice ? "命中 MADE" : "得分 PTS";
                int rackStockLeft = session != null ? Mathf.Clamp(session.RackStock + (session.HasHeldBall ? 1 : 0), 0, 5) : 5;
                string spotLabel = session != null ? session.ActiveSpotLabel : "弧顶";
                string camPresetName = cameraRig != null ? cameraRig.ActivePreset.ToString() switch
                {
                    "FirstPerson" => "第一人称",
                    "Broadcast" => "广播视角",
                    _ => "过肩视角"
                } : "视角";

                string bottomHint = isLastShotMode
                    ? lastShotController.PassWasIntercepted
                        ? "传球被断 · 球权丢失"
                        : lastShotController.IsWaitingForPass
                            ? "横移寻找空位 · 双手举高要球"
                            : "按住屏幕蓄力 · 松开出手 · 停在绿色甜区"
                    : (session != null && !session.HasHeldBall)
                        ? $"等待供球 · 球架余球 {session.RackStock}"
                        : (phase == RackRushPhase.Charging && session != null
                            ? $"蓄力 {session.Charge01 * 100.0:F0}% · 在绿色甜区松开出手"
                            : (motionSelected ? "双手举入黄框蓄力出手" : "按住屏幕蓄力 · 松开出手 · 停在绿色甜区"));

                float bottomHintAlpha = inPregameShow ? 0f : (onboard != null ? onboard.BottomHintAlpha : 1f);
                if (bottomHintAlpha <= 0.01f) bottomHint = string.Empty;

                // P0-06: Web 全站只有一个 #hint 元素（styles.css:54），tip()/tipLater() 都是
                // 临时改写它的文本、到期再恢复常驻文案，绝不会同时出现两行。旧 iOS 把
                // DrawTip 的黑框气泡和这条常驻 bottomHint 并列渲染，同一句「按住屏幕蓄力 ·
                // 松开出手」上下各一份，就是公告板点名的「重复提示字」。这里在临时提示
                // 生效期间抑制常驻文案，等价复刻 Web 的单元素覆盖语义。
                if (onboard != null && onboard.IsTipVisible) bottomHint = string.Empty;

                WebParityHudRenderer.DrawInGameHud(
                    safeGui,
                    scale,
                    activeMode,
                    isLastShotMode ? string.Empty : modeHeader,
                    isLastShotMode ? string.Empty : modeSub,
                    timerText,
                    timerLow,
                    scoreMainText,
                    scoreSubText,
                    rackStockLeft,
                    !isLastShotMode && session != null,
                    spotLabel,
                    session != null ? session.CurrentStreak : 0,
                    activeMode == GameModeKind.PercentBattle && session != null,
                    totalScore,
                    session != null ? session.OpponentScore : 0,
                    camPresetName,
                    audioHaptics != null && audioHaptics.IsMuted,
                    bottomHint,
                    cameraRig != null ? new System.Action(() => cameraRig.CycleCameraPreset()) : null,
                    audioHaptics != null ? new System.Action(() => audioHaptics.ToggleMute()) : null,
                    commandAdapter != null ? new System.Action(RequestPauseFromHud) : null,
                    bottomHintAlpha);

                if (isLastShotMode)
                {
                    WebParityHudRenderer.DrawLastShotScoreBox(
                        safeGui,
                        scale,
                        lastShotController.HomeTeamLabel,
                        lastShotController.HomeScore,
                        lastShotController.AwayTeamLabel,
                        lastShotController.AwayScore,
                        lastShotController.DailyAttemptStatusLabel,
                        lastShotController.IsOfficialAttempt);
                }

                // Mode-specific secondary pills on top-left below modeSub (never colliding with #courtTools on top-right)
                float leftX = safeGui.x + pad;
                float auxY = topY + 56 * scale;
                // UI-FINISH · 「切换点位」与 Web 主路径无对应，整组移除（自由练习/百分大战共用），
                // 也不保留任何占位与透明命中层。
                if (activeMode == GameModeKind.PercentBattle && session != null && session.SuperChanceOpen && liveDriver != null)
                {
                    if (WebParityHudRenderer.DrawCourtToolButton(new Rect(leftX, auxY, 108 * scale, 36 * scale), "中场 10 分", scale, highlight: true, glyph: AiBAVectorGlyphs.Glyph.Flame))
                        liveDriver.JumpToHalfcourtSuperSpot();
                }
                if (activeMode == GameModeKind.Panoramic && session != null)
                {
                    if (WebParityHudRenderer.DrawCourtToolButton(new Rect(leftX, auxY, 72 * scale, 36 * scale), "0° 归零", scale))
                    {
                        panoSimAngleDeg = 0f;
                        session.Panoramic.RecenterZero();
                    }
                    leftX += 78 * scale;
                    if (WebParityHudRenderer.DrawCourtToolButton(new Rect(leftX, auxY, 64 * scale, 36 * scale), $"{session.Panoramic.Gain:F1}x", scale))
                        session.Panoramic.CycleGain();
                    float sliderY = auxY + 44 * scale;
                    float newDeg = GUI.HorizontalSlider(new Rect(safeGui.x + pad, sliderY, 200 * scale, 24 * scale), panoSimAngleDeg, -80f, 80f);
                    if (Mathf.Abs(newDeg - panoSimAngleDeg) > 0.25f)
                    {
                        panoSimAngleDeg = newDeg;
                        session.Panoramic.SetSimulatedAngleDeg(panoSimAngleDeg);
                    }
                }
                if (activeMode == GameModeKind.LastShot && lastShotController != null)
                {
                    if (WebParityHudRenderer.DrawCourtToolButton(new Rect(leftX, auxY + 18 * scale, 104 * scale, 34 * scale), $"剧本 {lastShotController.ChallengeIndex + 1}/5", scale))
                        lastShotController.SelectNextChallenge();
                }
            }
            else if (inMenu)
            {
                // Top-left gear menu inside WebExactMainMenuDrawer owns Sound & Language toggles
                // so the cover hero stays 100% clutter-free like frozen Web.
            }

            // Hot Hand / Hero Moments Golden Banner (3/5/8 streaks & Buzzer Beater)
            if (liveDriver != null && !inMenu && !isResult && !isPaused && !string.IsNullOrEmpty(liveDriver.HeroBannerText))
            {
                var heroStyle = new GUIStyle(timerStyle)
                {
                    fontSize = Mathf.RoundToInt(24 * scale),
                    normal = { textColor = PhoneMenu.Gold }
                };
                GUI.Label(new Rect(safeGui.x, topY + 144 * scale, safeGui.width, 36 * scale), liveDriver.HeroBannerText, heroStyle);
            }

            // Event banner (SWISH! +2 PTS / MISS)
            if (presenter != null && !inMenu && !isResult && !isPaused && presenter.BannerRemainingSeconds > 0f && !string.IsNullOrEmpty(presenter.LastEventBanner))
            {
                var bannerStyle = new GUIStyle(timerStyle)
                {
                    fontSize = Mathf.RoundToInt(22 * scale),
                    normal = { textColor = presenter.LastShotMade ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.45f, 0.35f) }
                };
                GUI.Label(new Rect(safeGui.x, topY + 110 * scale, safeGui.width, 36 * scale), presenter.LastEventBanner, bannerStyle);
            }

            // Curved player-side Arc Power Meter (exact Web #playerPower SVG style — NO bottom black bar!)
            if (!inMenu && !isResult && !isPaused && session != null)
            {
                Color prevColor = GUI.color;
                bool isLastShot = activeMode == GameModeKind.LastShot && lastShotController != null;
                bool showPowerMeter = isLastShot || session.PowerMeterVisible;
                if (showPowerMeter)
                {
                    float power01 = isLastShot
                        ? Mathf.Clamp01((float)(lastShotController.Power / 100.0))
                        : Mathf.Clamp01((float)session.Charge01);
                    bool charging = isLastShot ? lastShotController.IsCharging : phase == RackRushPhase.Charging;
                    float ideal01 = isLastShot ? 0.74f : Mathf.Clamp01((float)(session.CurrentIdealPower / 100.0));
                    float sweet01 = isLastShot ? 0.075f : Mathf.Clamp((float)(session.CurrentSweetZone / 100.0), 0.03f, 0.14f);
                    var origin = session.CurrentShooterOrigin;
                    Vector3 shooterPos = new Vector3((float)origin.x, 0f, (float)origin.z);
                    bool isFp = cameraRig != null && cameraRig.ActivePreset.ToString() == "FirstPerson";
                    PlayerArcPowerMeter.Draw(safeGui, scale, power01, charging, ideal01, sweet01, shooterPos, isFp);
                }
                GUI.color = prevColor;
            }

            // First-run coach marks (web #obTip bubbles) + skippable pregame show button
            if (!inMenu && !isResult && !isPaused)
                pregameShow?.DrawSkipButton(safeGui, scale);
            if (coaching && onboard != null)
                onboard.DrawTip(safeGui, scale, true, activeMode);

            // Start Menu Overlay (with 2x2 Mode Selector: Classic, Speed 100, 3PT Contest, Practice)
            // WebExactMainMenuDrawer is the single writer for the cover backdrop, video, scrim, and menu UI.
            coverVideo?.SetMenuVisible(inMenu && !isResult && !isPaused && (formalMenu == null || formalMenu.ShowsCover));
            if (inMenu && liveDriver != null)
            {
                formalMenu?.Draw(safeGui, scale);
            }
            // Pause Overlay
            else if (isPaused && liveDriver != null && commandAdapter != null)
            {
                if (pausePanel == null) pausePanel = AiBAPausePanelController.Ensure(gameObject);
                pausePanel.Draw(safeGui, scale, BuildPauseView(activeMode, session, totalScore, timerSec));
            }
            // Result page and replay export.
            else if (isResult && liveDriver != null && session != null)
            {
                var persistence = PersistenceLeaderboardBridge.Current;
                var lastSyncReceipt = liveDriver.LastSyncReceipt;
                bool isLastShot = activeMode == GameModeKind.LastShot;
                bool passed = isLastShot ? lastShotController != null && lastShotController.IsWinner :
                    session.LevelResults.Count > 0 && session.LevelResults[session.LevelResults.Count - 1].Passed;
                var rankInfo = VictoryCinematicController.EvaluateRankStamp(totalScore, session.Makes, session.Attempts, session.BestStreak);
                var profile = persistence.GetProfile();
                bool zh = AiBALocalization.Current == AiBALanguage.ZhCN;
                string headline = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => zh
                        ? $"得分 {totalScore} PTS · 用时 {session.ElapsedTicks / 60f:F1}s"
                        : $"SCORE {totalScore} PTS · TIME {session.ElapsedTicks / 60f:F1}s",
                    GameModeKind.PercentBattle => zh
                        ? $"最终比分 你 {totalScore} : {session.OpponentScore} 对手 · {session.ElapsedTicks / 60f:F1}s"
                        : $"FINAL YOU {totalScore} : {session.OpponentScore} CPU · {session.ElapsedTicks / 60f:F1}s",
                    GameModeKind.ThreePointContest => zh
                        ? $"三分总分 {totalScore} / 34 · 目标 {levelTarget}"
                        : $"3PT SCORE {totalScore} / 34 · TARGET {levelTarget}",
                    GameModeKind.LastShot => lastShotController != null
                        ? (zh
                            ? $"终场比分 {lastShotController.HomeScore} : {lastShotController.AwayScore} · 剩余 {lastShotController.RemainingClockSeconds:F2}s"
                            : $"FINAL {lastShotController.HomeScore} : {lastShotController.AwayScore} · {lastShotController.RemainingClockSeconds:F2}s")
                        : (zh ? "绝杀挑战完成" : "CLUTCH SHOT COMPLETE"),
                    _ => zh
                        ? $"总分 {totalScore} PTS · 关目标 {levelTarget} 分"
                        : $"SCORE {totalScore} PTS · TARGET {levelTarget}"
                };
                var buttons = new System.Collections.Generic.List<(string label, System.Action action)>();
                if (isLastShot && lastShotController != null && lastShotController.HasShotReplay)
                    buttons.Add((zh ? "绝杀回放" : "REPLAY SHOT", () => lastShotController.ReplayLastShot()));
                if (replayBridge != null && replayBridge.ShowReplayAction)
                {
                    buttons.Add((replayBridge.ReplayActionLabel, () => replayBridge.ReplayAction(Camera.main, presenter?.FlightBallTransform)));
                    if (replayBridge.CanToggleCameraPip) buttons.Add((replayBridge.PipToggleLabel, replayBridge.ToggleCameraPip));
                }
                if (!isLastShot && ((profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null) ||
                    lastSyncReceipt.state == SubmissionSyncState.Failed))
                {
                    buttons.Add((zh ? "重试上传战绩" : "RETRY SYNC", liveDriver.RetryScoreSync));
                }
                buttons.Add(("分享战报", new System.Action(() =>
                {
                    string venueLabel = venueManager != null ? venueManager.ActiveVenueLabel : "复古球馆";
                    string playerName = PlayerPrefs.GetString("aiba_player_nickname_v1", "TigerBro");
                    float acc01 = session.Attempts > 0 ? Mathf.Clamp01(session.Makes / (float)session.Attempts) : 0.72f;
                    float streak01 = Mathf.Clamp01(session.BestStreak / 10f);
                    float clutch01 = passed ? 0.94f : 0.68f;
                    sharePosterData = new ShareCardPosterGenerator.ShareCardData
                    {
                        ModeTitle = activeMode switch
                        {
                            GameModeKind.RackRushSpeed100 => "百分竞速 · SPEED 100",
                            GameModeKind.PercentBattle => "百分大战 · BATTLE",
                            GameModeKind.ThreePointContest => "三分大赛 · 3PT CONTEST",
                            GameModeKind.LastShot => "绝杀时刻 · LAST SHOT",
                            _ => "投篮机挑战 · RACK RUSH"
                        },
                        VenueName = venueLabel,
                        PlayerName = playerName,
                        Score = totalScore,
                        Makes = session.Makes,
                        Attempts = session.Attempts,
                        BestStreak = session.BestStreak,
                        RankLetter = rankInfo.rank,
                        RankTitle = rankInfo.title,
                        FiveAxis01 = new[] { Mathf.Clamp01(totalScore / 120f), 0.78f, clutch01, acc01, Mathf.Max(0.45f, streak01) }
                    };
                    if (sharePosterTex != null) Destroy(sharePosterTex);
                    ShareCardPosterGenerator.ExportPosterPng(sharePosterData, out sharePosterTex, out shareSavedPath);
                    sharePreviewOpen = true;
                })));
                buttons.Add(("再来一局", () =>
                {
                    sharePreviewOpen = false;
                    replayBridge?.CancelExport();
                    if (isLastShot) replayBridge?.PrepareForModeWithoutRackRushReplay();
                    liveDriver.RetryInteractiveRun();
                }));
                buttons.Add(("返回封面", () => { sharePreviewOpen = false; replayBridge?.CancelExport(); formalMenu?.OpenMain(); liveDriver.QuitToMenu(); }));
                string modeTag = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => "SPEED 100 · 百分竞速",
                    GameModeKind.PercentBattle => "PERCENT BATTLE · 百分大战",
                    GameModeKind.ThreePointContest => "3PT CONTEST · 三分大赛",
                    GameModeKind.LastShot => "LAST SHOT · 绝杀时刻",
                    _ => "RACK RUSH · 投篮机挑战"
                };
                if (sharePreviewOpen)
                {
                    ShareCardPosterGenerator.DrawSharePreviewModal(
                        safeGui, scale, sharePosterTex, sharePosterData, shareSavedPath, () => sharePreviewOpen = false);
                }
                else
                {
                    WebParityHudRenderer.DrawResultScorecard(
                        safeGui,
                        scale,
                        modeTag,
                        rankInfo.rank,
                        rankInfo.title,
                        totalScore,
                        session.Makes,
                        session.Attempts,
                        session.BestStreak,
                        headline,
                        buttons);
                }
            }
        }

        /// <summary>
        /// M31-4 · The pause button must always open the panel. The old path only queued a Pause
        /// command, which the lockstep gate dropped whenever the tap did not land exactly on a sim
        /// tick, so three rounds of real taps left the panel closed. Ask the driver directly first
        /// and only fall back to the command queue if the direct switch did not take effect.
        /// </summary>
        private void RequestPauseFromHud()
        {
            if (liveDriver == null || liveDriver.IsInMenu || liveDriver.IsResultVisible) return;
            if (liveDriver.IsGameplayPaused) return;
            liveDriver.SetPausedDirect(true);
            if (!liveDriver.IsGameplayPaused) commandAdapter?.RequestPause();
        }

        private AiBAPausePanelController.View BuildPauseView(GameModeKind mode, RackRushSession session, int totalScore, float timerSec)
        {
            string modeLabel = mode switch
            {
                GameModeKind.PercentBattle => AiBALocalization.Current == AiBALanguage.ZhCN ? "百分大战" : "PERCENT BATTLE",
                GameModeKind.ThreePointContest => AiBALocalization.Current == AiBALanguage.ZhCN ? "三分大赛" : "3PT CONTEST",
                GameModeKind.RackRushSpeed100 => AiBALocalization.Current == AiBALanguage.ZhCN ? "百分竞速" : "SPEED 100",
                GameModeKind.FreePractice => AiBALocalization.Current == AiBALanguage.ZhCN ? "练习模式" : "PRACTICE",
                GameModeKind.Panoramic => AiBALocalization.Current == AiBALanguage.ZhCN ? "全景投篮" : "PANORAMIC",
                GameModeKind.LastShot => lastShotController != null && !string.IsNullOrEmpty(lastShotController.ActiveChallengeTitle)
                    ? lastShotController.ActiveChallengeTitle
                    : (AiBALocalization.Current == AiBALanguage.ZhCN ? "绝杀时刻" : "LAST SHOT"),
                _ => AiBALocalization.Current == AiBALanguage.ZhCN ? "投篮机挑战" : "RACK RUSH"
            };
            bool zh = AiBALocalization.Current == AiBALanguage.ZhCN;
            string progress = mode switch
            {
                GameModeKind.PercentBattle when session != null =>
                    zh ? $"你 {Mathf.Min(totalScore, 100)} : {Mathf.Min(session.OpponentScore, 100)} 对手"
                       : $"YOU {Mathf.Min(totalScore, 100)} : {Mathf.Min(session.OpponentScore, 100)} RIVAL",
                GameModeKind.LastShot when lastShotController != null =>
                    $"{lastShotController.HomeScore}:{lastShotController.AwayScore} · {lastShotController.RemainingClockSeconds:F1}s",
                GameModeKind.FreePractice => zh ? "热身中" : "WARMING UP",
                GameModeKind.Panoramic when session != null =>
                    zh ? $"命中 {session.Makes}/{session.Attempts} · {session.ActiveSpotLabel}"
                       : $"MADE {session.Makes}/{session.Attempts} · {session.ActiveSpotLabel}",
                GameModeKind.RackRushSpeed100 => zh ? $"{totalScore} 分 · {timerSec:F1} 秒" : $"{totalScore} PTS · {timerSec:F1}s",
                // UI-FINISH · 快照里的 level 已是 1-based（ClassicRackRush.cs:544 `level = levelIndex + 1`），
                // 旧代码再 +1 会把开局第 1 关错显成 L2。这里直接取 level 并夹到 >=1。
                GameModeKind.RackRushClassic when session != null =>
                    zh ? $"{totalScore} 分 · L{Mathf.Max(1, session.Current.level)}" : $"{totalScore} PTS · L{Mathf.Max(1, session.Current.level)}",
                _ => zh ? $"{totalScore} 分 · {timerSec:F1} 秒" : $"{totalScore} PTS · {timerSec:F1}s"
            };
            string cameraLabel = cameraRig != null ? cameraRig.ActivePreset switch
            {
                GymCameraPreset.FirstPerson => zh ? "第一人称" : "1ST PERSON",
                GymCameraPreset.Match => zh ? "球员跟随" : "FOLLOW CAM",
                GymCameraPreset.BroadcastCorner => zh ? "转播视角" : "BROADCAST",
                GymCameraPreset.Shoulder => zh ? "转播过肩" : "OVER SHOULDER",
                GymCameraPreset.CustomViewA => zh ? "自定义视角 1" : "CUSTOM 1",
                GymCameraPreset.CustomViewB => zh ? "自定义视角 2" : "CUSTOM 2",
                GymCameraPreset.PregameOrbit => zh ? "环绕视角" : "ORBIT",
                GymCameraPreset.Front => zh ? "正面视角" : "FRONT",
                GymCameraPreset.SideClear => zh ? "侧翼视角" : "SIDE CLEAR",
                _ => zh ? "球员跟随" : "FOLLOW CAM"
            } : (zh ? "球员跟随" : "FOLLOW CAM");
            return new AiBAPausePanelController.View(
                modeLabel,
                progress,
                cameraLabel,
                audioHaptics != null && audioHaptics.IsMuted,
                () => commandAdapter.RequestResume(),
                () => liveDriver.RetryInteractiveRun(),
                () => { formalMenu?.OpenMain(); liveDriver.QuitToMenu(); },
                () => cameraRig?.CycleCameraPreset(),
                () => audioHaptics?.ToggleMute(),
                () => pausePanel?.OpenSettingsSubpanel(),
                slot => OpenCustomCameraEditor(slot));
        }

        /// <summary>
        /// 打开调镜（等价 Web 设置面板点「调整」→ beginCustomCameraEdit(slot)）。
        /// 暂停期间 Time.timeScale 保持 1，相机 LateUpdate 持续求解，因此拖动即所见即所得。
        /// </summary>
        private void OpenCustomCameraEditor(int slot)
        {
            if (cameraRig == null) return;
            if (customCameraEditor == null)
                customCameraEditor = AiBACustomCameraEditor.Ensure(gameObject);
            if (customCameraEditor == null) return;
            customCameraEditor.Open(cameraRig, slot);
        }

        private void StartSelectedMode()
        {
            if (liveDriver == null) return;
            if (venueManager != null && liveDriver.Session != null)
                liveDriver.Session.SetPhysicsProfile(venueManager.GetActivePhysicsProfile());
            if (liveDriver.SelectedMode == GameModeKind.LastShot)
            {
                EnsureLastShotController();
                replayBridge?.PrepareForModeWithoutRackRushReplay();
            }
            else
            {
                lastShotController?.StopAndClear();
            }
            // M31-2 · Web starts the run immediately (src/main-menu.js startMode -> game-loop boot).
            // The MATCHUP pregame show no longer locks the run; it stays available for editor tests only.
            if (pregameShow != null && pregameShow.Phase != AiBAPregameShowController.PregamePhase.Idle)
                pregameShow.SkipShow();
            liveDriver.SetPregameLocked(false);
            liveDriver.StartInteractiveRun();
        }

        private void EnsureHintSessionSubscription(RackRushSession session)
        {
            if (subscribedHintSession == session) return;
            if (subscribedHintSession != null)
                subscribedHintSession.NoticePublished -= HandleHintSessionNotice;
            subscribedHintSession = session;
            if (subscribedHintSession != null)
                subscribedHintSession.NoticePublished += HandleHintSessionNotice;
        }

        private void HandleHintSessionNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.ShotResolved && notice.made)
                onboard?.RecordSuccessfulShot();
        }

        private void OnDestroy()
        {
            if (subscribedHintSession != null)
            {
                subscribedHintSession.NoticePublished -= HandleHintSessionNotice;
                subscribedHintSession = null;
            }
        }

        private void RetryPendingSync()
        {
            if (liveDriver == null || PersistenceLeaderboardBridge.LocalWorkerUrl == null) return;
            liveDriver.RetryScoreSync();
        }
    }
}
