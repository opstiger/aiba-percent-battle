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
        private TrainingGymLiveReplayBridge replayBridge;
        private IndoorArenaAtmosphere arenaAtmosphere;
        private TrainingGymAudioHaptics audioHaptics;
        private VenuePresetManager venueManager;
        private PlayerRosterSwitcher rosterSwitcher;
        private LastShotLiveController lastShotController;
        private float panoSimAngleDeg;
        private bool showVenuePicker;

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
            venueManager = FindFirstObjectByType<VenuePresetManager>() ?? gameObject.AddComponent<VenuePresetManager>();
            rosterSwitcher = FindFirstObjectByType<PlayerRosterSwitcher>() ?? gameObject.AddComponent<PlayerRosterSwitcher>();
            if (FindFirstObjectByType<MotionPackPlaybackDriver>() == null)
                gameObject.AddComponent<MotionPackPlaybackDriver>();
            if (FindFirstObjectByType<TrainingGymSpotSynchronizer>() == null)
                gameObject.AddComponent<TrainingGymSpotSynchronizer>();
        }

        private void OnGUI()
        {
            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(
                safe.x,
                Screen.height - (safe.y + safe.height),
                safe.width,
                safe.height
            );

            float pad = safeGui.width * 0.035f;
            float scale = PhoneMenu.Scale(safeGui);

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
            bool inMenu = liveDriver == null || liveDriver.IsInMenu;
            bool isResult = liveDriver != null && liveDriver.IsResultVisible;
            bool isPaused = liveDriver != null && !inMenu && !isResult && liveDriver.IsGameplayPaused;

            int level = session != null && !inMenu ? session.Current.level : 1;
            int totalScore = session != null && !inMenu ? session.Current.totalScore : 0;
            int levelScore = session != null && !inMenu ? session.LevelScore : 0;
            int levelTarget = session != null && !inMenu && session.LevelTarget > 0 ? session.LevelTarget : 20;
            GameModeKind activeMode = session != null ? session.Mode : GameModeKind.RackRushClassic;
            ContestTournamentSession tournament = liveDriver != null ? liveDriver.ContestTournament : null;
            if (isResult && activeMode == GameModeKind.LastShot && lastShotController != null && lastShotController.IsReplaying)
                return;
            float timerSec = session != null && !inMenu
                ? ((activeMode == GameModeKind.RackRushSpeed100 || activeMode == GameModeKind.PercentBattle) ? session.ElapsedTicks / 60f : session.Current.remainingTicks / 60f)
                : 30.0f;
            RackRushPhase phase = session != null && !inMenu ? session.Current.phase : RackRushPhase.Ready;

            bool motionSelected = visionGuide != null && visionGuide.Model.State != VisionSessionState.Off &&
                visionGuide.Model.State != VisionSessionState.TouchFallback && visionGuide.Model.State != VisionSessionState.PermissionDenied;
            // Top safe-area bar: Mode Header | Timer | Score + Pause button
            float topY = safeGui.y + pad;
            if (!inMenu && !isPaused && !isResult)
            {
                string modeHeader = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => AiBALocalization.T("mode.speed100"),
                    GameModeKind.PercentBattle => $"BATTLE · YOU {totalScore} : {session.OpponentScore} CPU",
                    GameModeKind.ThreePointContest => session.IsContestTieBreak
                        ? $"{AiBALocalization.T("mode.contest")} · SUDDEN DEATH"
                        : $"{AiBALocalization.T("mode.contest")} · {(tournament?.Stage == ContestTournamentStage.Final ? "FINAL" : "SEMIFINAL")}" +
                          (session.IsContestDeepShot ? " · DEEP BALL" : $" · {session.ActiveSpotIndex + 1}/5"),
                    GameModeKind.FreePractice => AiBALocalization.T("mode.practice"),
                    GameModeKind.Panoramic => $"{AiBALocalization.T("mode.panoramic")} · {session.Panoramic.CurrentAngleDeg:+0;-0;0}°",
                    GameModeKind.LastShot => lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.ActiveChallengeTitle} · {lastShotController.HomeScore}:{lastShotController.AwayScore}"
                        : AiBALocalization.T("mode.lastshot"),
                    _ => $"RACK RUSH · L{level}"
                };
                string modeSub = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => $"Race to {levelTarget} · 3/4 PTS",
                    GameModeKind.PercentBattle => $"{session.ActiveSpotLabel} · {session.ActiveBattleSpotPoints} PTS" + (session.SuperChanceOpen ? " · 10PT OPEN!" : ""),
                    GameModeKind.ThreePointContest => session.IsContestTieBreak
                        ? $"{session.ActiveSpotLabel} · {session.Attempts}/{session.ContestAttemptLimit} · 3 PTS"
                        : $"{session.ActiveSpotLabel} · {session.Attempts}/{session.ContestAttemptLimit}"
                          + (session.IsContestDeepShot ? " · 3 PTS" : session.ActiveSpotIndex == session.ContestMoneyRackIndex ? " · MONEY RACK" : ""),
                    GameModeKind.FreePractice => $"{session.ActiveSpotLabel} · Streak {session.CurrentStreak}",
                    GameModeKind.Panoramic => $"{session.ActiveSpotLabel} · Gain {session.Panoramic.Gain:F1}x",
                    GameModeKind.LastShot => lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.Phase} · {lastShotController.RemainingClockSeconds:F2}s"
                        : "5v5 Clutch Play",
                    _ => $"Level {levelScore} / {levelTarget}"
                };
                string timerText = activeMode == GameModeKind.ThreePointContest && session.IsContestTieBreak
                    ? "SUDDEN"
                    : (activeMode == GameModeKind.FreePractice || activeMode == GameModeKind.Panoramic)
                    ? "FREE"
                    : (activeMode == GameModeKind.LastShot && lastShotController != null && lastShotController.Session != null
                        ? $"{lastShotController.RemainingClockSeconds:F2}"
                        : $"{timerSec:F1}");

                GUI.Label(new Rect(safeGui.x + pad, topY, 220 * scale, 26 * scale), modeHeader, headerStyle);
                GUI.Label(new Rect(safeGui.x + pad, topY + 22 * scale, 185 * scale, 26 * scale), modeSub, subStyle);
                GUI.Label(new Rect(safeGui.x + safeGui.width * 0.5f - 70 * scale, topY, 140 * scale, 34 * scale),
                    timerText, timerStyle);

                float pauseBtnW = 48 * scale;
                var rightHeader = new GUIStyle(headerStyle) { alignment = TextAnchor.UpperRight };
                string rightStat = activeMode == GameModeKind.LastShot && lastShotController != null
                    ? $"{lastShotController.HomeScore}:{lastShotController.AwayScore}"
                    : activeMode == GameModeKind.FreePractice ? $"{session.Makes}/{session.Attempts}" : $"{totalScore} PTS";
                GUI.Label(new Rect(safeGui.xMax - pad - pauseBtnW - 120 * scale, topY, 114 * scale, 26 * scale),
                    rightStat, rightHeader);

                if (commandAdapter != null)
                {
                    if (PhoneMenu.Button(new Rect(safeGui.xMax - pad - pauseBtnW, topY, pauseBtnW, 48 * scale), "Ⅱ", btnStyle))
                    {
                        commandAdapter.RequestPause();
                    }
                }

                float btnY = topY + 56 * scale;
                float leftX = safeGui.x + pad;
                if (cameraRig != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 128 * scale, 48 * scale), $"Cam: {cameraRig.ActivePreset}", btnStyle))
                        cameraRig.CycleCameraPreset();
                    leftX += 136 * scale;
                }
                if (audioHaptics != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 88 * scale, 48 * scale), audioHaptics.IsMuted ? "Muted" : "Sound", btnStyle))
                        audioHaptics.ToggleMute();
                    leftX += 96 * scale;
                }
                if ((activeMode == GameModeKind.FreePractice || activeMode == GameModeKind.PercentBattle) && liveDriver != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 106 * scale, 48 * scale), "Next Spot", btnStyle))
                        liveDriver.CyclePracticeSpot();
                    leftX += 114 * scale;
                }
                if (activeMode == GameModeKind.PercentBattle && session != null && session.SuperChanceOpen && liveDriver != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 118 * scale, 48 * scale), AiBALocalization.T("hud.super_10pt"), btnStyle, true))
                        liveDriver.JumpToHalfcourtSuperSpot();
                }
                if (activeMode == GameModeKind.Panoramic && session != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 82 * scale, 48 * scale), "0° Zero", btnStyle))
                    {
                        panoSimAngleDeg = 0f;
                        session.Panoramic.RecenterZero();
                    }
                    leftX += 88 * scale;
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 76 * scale, 48 * scale), $"{session.Panoramic.Gain:F1}x", btnStyle))
                        session.Panoramic.CycleGain();
                    leftX += 82 * scale;
                    float sliderY = btnY + 56 * scale;
                    float newDeg = GUI.HorizontalSlider(new Rect(safeGui.x + pad, sliderY, 220 * scale, 26 * scale), panoSimAngleDeg, -80f, 80f);
                    if (Mathf.Abs(newDeg - panoSimAngleDeg) > 0.25f)
                    {
                        panoSimAngleDeg = newDeg;
                        session.Panoramic.SetSimulatedAngleDeg(panoSimAngleDeg);
                    }
                }
                if (activeMode == GameModeKind.LastShot && lastShotController != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 128 * scale, 48 * scale), $"Stage {lastShotController.ChallengeIndex + 1}/5", btnStyle))
                        lastShotController.SelectNextChallenge();
                }
            }
            else if (inMenu)
            {
                float topBtnX = safeGui.x + pad;
                if (audioHaptics != null)
                {
                    if (PhoneMenu.Button(new Rect(topBtnX, safeGui.y + 14f * scale, 96 * scale, 44 * scale), audioHaptics.IsMuted ? "Muted" : "Sound", btnStyle))
                        audioHaptics.ToggleMute();
                    topBtnX += 104 * scale;
                }
                if (PhoneMenu.Button(new Rect(topBtnX, safeGui.y + 14f * scale, 84 * scale, 44 * scale), AiBALocalization.Current == AiBALanguage.ZhCN ? "中文/EN" : "EN/中文", btnStyle))
                    AiBALocalization.ToggleLanguage();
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

            // Bottom safe-area: live RackStock 5-ball pips + Power meter + status line
            if (!inMenu && !isResult && !isPaused && session != null)
            {
                float barW = Mathf.Min(safeGui.width - pad * 2f, 340f * scale);
                float barH = 18f * scale;
                float barX = safeGui.x + (safeGui.width - barW) * 0.5f;
                float barY = safeGui.yMax - pad - 56f * scale;

                Color prevColor = GUI.color;
                int rackStock = Mathf.Clamp(session.RackStock, 0, 5);
                bool isLastShot = activeMode == GameModeKind.LastShot && lastShotController != null;
                if (!isLastShot)
                {
                    // 5-ball rack pip indicator (remaining rack stock + currently held ball)
                    int totalLeft = Mathf.Clamp(rackStock + (session.HasHeldBall ? 1 : 0), 0, 5);
                    float pipSize = 14f * scale;
                    float pipGap = 8f * scale;
                    float pipsTotalW = 5 * pipSize + 4 * pipGap;
                    float pipStartX = safeGui.x + (safeGui.width - pipsTotalW) * 0.5f;
                    float pipY = barY - pipSize - 10f * scale;
                    for (int i = 0; i < 5; i++)
                    {
                        bool available = i >= (5 - totalLeft);
                        bool moneyBall = i == 4;
                        GUI.color = available
                            ? (moneyBall ? new Color(1f, 0.84f, 0.22f, 1f) : new Color(0.95f, 0.45f, 0.14f, 1f))
                            : new Color(0.35f, 0.37f, 0.42f, 0.45f);
                        GUI.DrawTexture(new Rect(pipStartX + i * (pipSize + pipGap), pipY, pipSize, pipSize), Texture2D.whiteTexture);
                    }
                }

                // Last Shot owns its own charge model; never display Rack Rush power for this mode.
                bool showPowerMeter = isLastShot || session.PowerMeterVisible;
                if (showPowerMeter)
                {
                    float power01 = isLastShot
                        ? Mathf.Clamp01((float)(lastShotController.Power / 100.0))
                        : Mathf.Clamp01((float)session.Charge01);
                    bool charging = isLastShot ? lastShotController.IsCharging : phase == RackRushPhase.Charging;
                    GUI.color = Color.white;
                    GUI.Box(new Rect(barX, barY, barW, barH), GUIContent.none);
                    // Last Shot's 74 ± 7.5 release window; Rack Rush keeps its own calibrated zone.
                    GUI.color = new Color(0.22f, 0.85f, 0.42f, 0.55f);
                    float sweetStart = isLastShot ? 0.665f : 0.68f;
                    float sweetWidth = isLastShot ? 0.15f : 0.12f;
                    if (activeMode == GameModeKind.ThreePointContest)
                    {
                        sweetStart = Mathf.Clamp01((float)((session.ShotIdealPower - session.ShotSweetZone) / 100));
                        float sweetEnd = Mathf.Clamp01((float)((session.ShotIdealPower + session.ShotSweetZone) / 100));
                        sweetWidth = sweetEnd - sweetStart;
                    }
                    GUI.DrawTexture(new Rect(barX + barW * sweetStart, barY + 2f, barW * sweetWidth, barH - 4f), Texture2D.whiteTexture);
                    GUI.color = charging ? new Color(1f, 0.68f, 0.15f, 0.95f) : new Color(0.4f, 0.72f, 1f, 0.75f);
                    GUI.DrawTexture(new Rect(barX + 2f, barY + 2f, (barW - 4f) * power01, barH - 4f), Texture2D.whiteTexture);
                }
                GUI.color = prevColor;

                string statusLine = isLastShot
                    ? lastShotController.PassWasIntercepted
                        ? "Pass intercepted · possession lost"
                        : lastShotController.IsWaitingForPass && activeMode == GameModeKind.LastShot
                            ? "Move sideways to find space · raise both hands to call for the pass"
                            : lastShotController.Phase switch
                    {
                        LastShotPhase.LivePlay when lastShotController.TmacCampaign?.IsSelfDribbling == true =>
                            "Dribbling up court · get ready to shoot",
                        LastShotPhase.LivePlay => "Pass incoming · get ready",
                        LastShotPhase.PassInFlight => "Pass in the air · prepare to catch and shoot",
                        LastShotPhase.CatchAndShoot => lastShotController.IsCharging
                            ? $"Charging {lastShotController.Power:F0}% · Release at 67–82%"
                            : (motionSelected ? "Hands in yellow · Release at 67–82%" : "Hold screen · Release at 67–82%"),
                        LastShotPhase.BallInFlight => lastShotController.ContestResult switch
                        {
                            LastShotContestResult.Blocked => "Shot blocked",
                            LastShotContestResult.Pressured => "Shot contested",
                            _ => "Shot in flight · wait for the result"
                        },
                        LastShotPhase.FoulCall => lastShotController.TmacCampaign != null
                            ? "Shooting foul · bonus free throw incoming"
                            : (lastShotController.Session != null && lastShotController.Session.FoulAndOne
                                ? "Shooting foul · and-one free throw incoming"
                                : "Shooting foul · three free throws incoming"),
                        LastShotPhase.FreeThrowPause => lastShotController.TmacCampaign != null
                            ? "Bonus free throw · prepare to shoot"
                            : lastShotController.Session.FreeThrowsRemaining > 0
                                ? $"Free throw {lastShotController.Session.FreeThrowsTaken} settled · next attempt"
                                : "Final free throw settled · resolving possession",
                        LastShotPhase.FreeThrowReady => lastShotController.TmacCampaign != null
                            ? "Bonus free throw · hold to charge, release in the green zone"
                            : $"Free throw {lastShotController.Session.FreeThrowsTaken + 1} / {lastShotController.Session.FreeThrowsTaken + lastShotController.Session.FreeThrowsRemaining} · hold to charge",
                        LastShotPhase.Interlude => "Next possession incoming",
                        LastShotPhase.Overtime => "Tie game · overtime",
                        _ => "Last Shot"
                    }
                    : !session.HasHeldBall
                        ? $"Waiting for Ball · Rack Stock: {rackStock}"
                        : (phase == RackRushPhase.Charging
                            ? $"Charging {session.Charge01 * 100.0:F0}% · Release in Green Zone"
                            : (motionSelected ? "Both hands in yellow to charge" : $"Rack Stock: {rackStock} · Hold screen to shoot"));
                var statusRect = new Rect(barX, barY + barH + 6f * scale, barW, 27f * scale);
                PhoneMenu.Fill(statusRect, new Color(0.03f, 0.05f, 0.08f, 0.85f));
                GUI.Label(statusRect, statusLine, subStyle);
            }

            // Start Menu Overlay (with 2x2 Mode Selector: Classic, Speed 100, 3PT Contest, Practice)
            if (inMenu && liveDriver != null)
            {
                var persistence = PersistenceLeaderboardBridge.Current;
                var profile = persistence.GetProfile();
                string envTag = persistence.IsTestBuild ? $" [{persistence.ActiveEnvironment.ToString().ToUpperInvariant()}]" : "";
                string recordLine = profile.totalRuns > 0
                    ? $"\nBest: {profile.bestRackRushScore} PTS · Runs: {profile.totalRuns}{envTag}"
                    : $"\nLocal Profile Ready{envTag}";
                string modeDesc = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => "Race to 100 PTS · 3/4 PTS per shot",
                    GameModeKind.PercentBattle => "First to 100 PTS vs AI · 3/5/10 PT spots",
                    GameModeKind.ThreePointContest => "70s · 27 shots · top 2 advance · final + sudden death",
                    GameModeKind.FreePractice => "No timer · Switch all 5 three-point spots",
                    GameModeKind.Panoramic => "360° 3PT Arc · iOS CoreMotion Gyro + Slider",
                    GameModeKind.LastShot => "5v5 Clutch Moments · Finals / G7 / Corner / T-Mac 35s",
                    _ => "6-Level Classic · Indoor Top of the Key"
                };
                string controlHint = motionSelected
                    ? "Motion camera selected · Both hands in yellow."
                    : AiBALocalization.T("hud.hold_shoot");
                string menuTitle = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => AiBALocalization.T("mode.speed100"),
                    GameModeKind.PercentBattle => AiBALocalization.T("mode.battle"),
                    GameModeKind.ThreePointContest => AiBALocalization.T("mode.contest"),
                    GameModeKind.FreePractice => AiBALocalization.T("mode.practice"),
                    GameModeKind.Panoramic => AiBALocalization.T("mode.panoramic"),
                    GameModeKind.LastShot => AiBALocalization.T("mode.lastshot"),
                    _ => AiBALocalization.T("mode.classic")
                };
                string startLabel = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => "Start Speed 100",
                    GameModeKind.PercentBattle => "Start Percent Battle",
                    GameModeKind.ThreePointContest => "Start 3PT Contest",
                    GameModeKind.FreePractice => "Start Practice",
                    GameModeKind.Panoramic => "Start Panoramic 360",
                    GameModeKind.LastShot => "Start Last Shot 5v5",
                    _ => "Start Rack Rush"
                };
                string menuBody = $"{modeDesc}\n{controlHint}{recordLine}";
                if (profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null)
                    menuBody += $"\nPending scores: {profile.pendingRetryCount}";

                if (showVenuePicker && venueManager != null)
                {
                    DrawVenuePickerModal(safeGui, scale, venueManager, liveDriver, () => showVenuePicker = false);
                }
                else
                {
                    DrawStartMenuCard(safeGui, scale, menuTitle, menuBody, activeMode, liveDriver.SelectMode, btnStyle,
                        venueManager != null ? $"Court ({(int)venueManager.ActiveVenue + 1}/15): {venueManager.ActiveVenueLabel} ▾" : null,
                        () => showVenuePicker = true,
                        rosterSwitcher != null ? $"Player: {rosterSwitcher.ActivePlayerName}" : null,
                        () => rosterSwitcher?.CycleNextPlayer(),
                    startLabel,
                    () =>
                    {
                        if (venueManager != null && liveDriver.Session != null)
                            liveDriver.Session.SetPhysicsProfile(venueManager.GetActivePhysicsProfile());
                        if (activeMode == GameModeKind.LastShot)
                        {
                            EnsureLastShotController();
                            replayBridge?.PrepareForModeWithoutRackRushReplay();
                        }
                        else
                        {
                            lastShotController?.StopAndClear();
                        }
                        if (activeMode == GameModeKind.ThreePointContest && rosterSwitcher != null)
                            liveDriver.SetContestPlayerId(rosterSwitcher.ActivePlayerId);
                        liveDriver.StartInteractiveRun();
                    },
                    profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null
                        ? new System.Action(liveDriver.RetryScoreSync) : null);
                }
            }
            // Pause Overlay
            else if (isPaused && liveDriver != null && commandAdapter != null)
            {
                string pausedHeadline = activeMode == GameModeKind.LastShot && lastShotController != null
                    ? $"Score: {lastShotController.HomeScore}:{lastShotController.AwayScore}  |  Time: {lastShotController.RemainingClockSeconds:F1}s"
                    : $"Score: {totalScore} PTS  |  Time: {timerSec:F1}s";
                DrawModalCard(safeGui, scale, "PAUSED", pausedHeadline, btnStyle,
                    ("Resume", () => commandAdapter.RequestResume()),
                    ("Retry Run", () => liveDriver.RetryInteractiveRun()),
                    ("Quit to Menu", () => liveDriver.QuitToMenu()));
            }
            // Result page and replay export.
            else if (isResult && liveDriver != null && session != null)
            {
                var persistence = PersistenceLeaderboardBridge.Current;
                var lastSyncReceipt = liveDriver.LastSyncReceipt;
                bool isLastShot = activeMode == GameModeKind.LastShot;
                bool passed = isLastShot ? lastShotController != null && lastShotController.IsWinner :
                    session.LevelResults.Count > 0 && session.LevelResults[session.LevelResults.Count - 1].Passed;
                float acc = session.Attempts > 0 ? (session.Makes * 100f) / session.Attempts : 0f;
                string title = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => passed ? "100 PTS CLEAR!" : "SPEED 100",
                    GameModeKind.PercentBattle => passed ? "BATTLE VICTORY!" : "CPU REACHED 100",
                    GameModeKind.ThreePointContest => tournament != null ? tournament.ResultTitle : "CONTEST ROUND COMPLETE",
                    GameModeKind.LastShot => passed ? "GAME WINNER!" :
                        lastShotController != null && lastShotController.PassWasIntercepted ? "PASS INTERCEPTED" :
                        lastShotController != null && lastShotController.Phase == LastShotPhase.Overtime
                            ? "TIE GAME · OVERTIME" :
                        lastShotController != null && lastShotController.Phase == LastShotPhase.BuzzerExpired
                            ? "BUZZER EXPIRED" : "LAST SHOT COMPLETE",
                    _ => passed ? "LEVEL CLEAR" : "RUN COMPLETE"
                };
                var profile = persistence.GetProfile();
                string syncNote = profile.pendingRetryCount == 0 && lastSyncReceipt.state == SubmissionSyncState.OfflineQueued
                    ? $"\nBest: {profile.bestRackRushScore} PTS · Score synced."
                    : (!string.IsNullOrEmpty(lastSyncReceipt.message)
                        ? $"\nBest: {profile.bestRackRushScore} PTS · {lastSyncReceipt.message}" : "");
                string replayStatus = replayBridge == null ? "" : string.IsNullOrEmpty(replayBridge.LastExportStatus)
                    ? replayBridge.ReplayAvailabilityNote : replayBridge.LastExportStatus;
                string replayNote = string.IsNullOrEmpty(replayStatus) ? "" : $"\n{replayStatus}";
                string headline = activeMode switch
                {
                    GameModeKind.RackRushSpeed100 => $"Score: {totalScore} PTS · Time: {session.ElapsedTicks / 60f:F1}s",
                    GameModeKind.PercentBattle => $"Final Score: YOU {totalScore} : {session.OpponentScore} CPU ({session.ElapsedTicks / 60f:F1}s)",
                    GameModeKind.ThreePointContest => tournament != null
                        ? $"{tournament.ResultSummary}\nThis round: {totalScore} / {(session.IsContestTieBreak ? 3 : ClassicRackRush.ContestMaxPoints)} PTS"
                        : $"Score: {totalScore} / {ClassicRackRush.ContestMaxPoints} PTS",
                    GameModeKind.LastShot => lastShotController != null
                        ? $"Final Score: {lastShotController.HomeScore} : {lastShotController.AwayScore} · {lastShotController.RemainingClockSeconds:F2}s"
                        : "Last Shot complete",
                    _ => $"Final Score: {totalScore} PTS (Target {levelTarget})"
                };
                string summary = isLastShot ? $"{headline}{replayNote}" :
                    $"{headline}\nMade: {session.Makes} / {session.Attempts} ({acc:F0}%){syncNote}{replayNote}";
                var buttons = new System.Collections.Generic.List<(string label, System.Action action)>();
                if (isLastShot && lastShotController != null && lastShotController.HasShotReplay)
                    buttons.Add(("Replay Shot", () => lastShotController.ReplayLastShot()));
                if (replayBridge != null && replayBridge.ShowReplayAction)
                {
                    buttons.Add((replayBridge.ReplayActionLabel, () => replayBridge.ReplayAction(Camera.main, presenter?.FlightBallTransform)));
                    if (replayBridge.CanToggleCameraPip) buttons.Add((replayBridge.PipToggleLabel, replayBridge.ToggleCameraPip));
                }
                if (!isLastShot && ((profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null) ||
                    lastSyncReceipt.state == SubmissionSyncState.Failed))
                {
                    buttons.Add(("Retry Score Sync", liveDriver.RetryScoreSync));
                }
                if (activeMode == GameModeKind.ThreePointContest && tournament != null)
                {
                    if (tournament.Stage == ContestTournamentStage.AdvanceToFinal)
                        buttons.Insert(0, ("Start Final", () => liveDriver.AdvanceContestTournament()));
                    else if (tournament.Stage == ContestTournamentStage.AdvanceToTiebreak)
                        buttons.Insert(0, ("Start Sudden Death", () => liveDriver.AdvanceContestTournament()));
                    else if (tournament.Stage == ContestTournamentStage.Champion || tournament.Stage == ContestTournamentStage.RunnerUp ||
                             tournament.Stage == ContestTournamentStage.Eliminated)
                        buttons.Insert(0, ("New Tournament", () => liveDriver.StartNewContestTournament()));
                }
                else
                {
                    buttons.Add(("Retry Run", () =>
                    {
                        replayBridge?.CancelExport();
                        if (isLastShot) replayBridge?.PrepareForModeWithoutRackRushReplay();
                        liveDriver.RetryInteractiveRun();
                    }));
                }
                buttons.Add(("Back to Menu", () => { replayBridge?.CancelExport(); liveDriver.QuitToMenu(); }));
                DrawModalCard(safeGui, scale, title, summary, btnStyle, buttons.ToArray());
            }
        }

        private static void DrawStartMenuCard(
            Rect safeGui,
            float scale,
            string title,
            string body,
            GameModeKind activeMode,
            System.Action<GameModeKind> onSelectMode,
            GUIStyle btnStyle,
            string courtLabel,
            System.Action onCycleCourt,
            string playerLabel,
            System.Action onCyclePlayer,
            string startLabel,
            System.Action onStart,
            System.Action onRetrySync)
        {
            float w = Mathf.Min(safeGui.width - 32f * scale, 356f * scale);
            float inset = 18f * scale;
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(26 * scale), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft, normal = { textColor = PhoneMenu.Gold }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15.5f * scale), wordWrap = true,
                alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white }
            };
            var tabStyle = new GUIStyle(btnStyle) { fontSize = Mathf.RoundToInt(14.5f * scale) };
            float bodyH = bodyStyle.CalcHeight(new GUIContent(body), w - 2 * inset);
            int extraBtns = 1 + (onRetrySync != null ? 1 : 0) + (!string.IsNullOrEmpty(courtLabel) ? 1 : 0) + (!string.IsNullOrEmpty(playerLabel) ? 1 : 0);
            float tabsH = 196f * scale;
            float h = (92f + 52f * extraBtns) * scale + bodyH + tabsH;
            var card = new Rect(safeGui.center.x - w / 2, safeGui.center.y - h / 2, w, h);
            AiBAGlassUiKit.DrawGlassPanel(card);
            PhoneMenu.Fill(new Rect(card.x + 18f * scale, card.y + 1f, card.width - 36f * scale, 2.5f * scale), PhoneMenu.Gold);

            float x = card.x + inset, width = w - 2 * inset;
            GUI.Label(new Rect(x, card.y + 12f * scale, width, 36f * scale), title, titleStyle);
            GUI.Label(new Rect(x, card.y + 50f * scale, width, bodyH), body, bodyStyle);

            // Full 7-Mode Selector Grid (3 rows x 2 cols + full-width Last Shot 5v5)
            float y = card.y + 60f * scale + bodyH;
            float gap = 8f * scale;
            float halfW = (width - gap) * 0.5f;
            float tabH = 40f * scale;
            var modes = new (GameModeKind kind, string label)[]
            {
                (GameModeKind.RackRushClassic, "Classic"),
                (GameModeKind.RackRushSpeed100, "Speed 100"),
                (GameModeKind.ThreePointContest, "3PT Contest"),
                (GameModeKind.FreePractice, "Practice"),
                (GameModeKind.PercentBattle, "Battle vs AI"),
                (GameModeKind.Panoramic, "Panoramic 360")
            };
            for (int i = 0; i < modes.Length; i++)
            {
                float tx = x + (i % 2) * (halfW + gap);
                float ty = y + (i / 2) * (tabH + gap);
                if (PhoneMenu.Button(new Rect(tx, ty, halfW, tabH), modes[i].label, tabStyle, modes[i].kind == activeMode))
                    onSelectMode?.Invoke(modes[i].kind);
            }
            float lastShotY = y + 3 * (tabH + gap);
            if (PhoneMenu.Button(new Rect(x, lastShotY, width, tabH), "The Last Shot (5v5 Clutch)", tabStyle, activeMode == GameModeKind.LastShot))
                onSelectMode?.Invoke(GameModeKind.LastShot);

            y += tabsH + 4f * scale;
            if (!string.IsNullOrEmpty(courtLabel))
            {
                if (PhoneMenu.Button(new Rect(x, y, width, 44f * scale), courtLabel, tabStyle))
                    onCycleCourt?.Invoke();
                y += 50f * scale;
            }
            if (!string.IsNullOrEmpty(playerLabel))
            {
                if (PhoneMenu.Button(new Rect(x, y, width, 44f * scale), playerLabel, tabStyle))
                    onCyclePlayer?.Invoke();
                y += 50f * scale;
            }
            if (PhoneMenu.Button(new Rect(x, y, width, 50f * scale), startLabel, btnStyle, true))
                onStart?.Invoke();
            if (onRetrySync != null)
            {
                y += 56f * scale;
                if (PhoneMenu.Button(new Rect(x, y, width, 46f * scale), "Retry Score Sync", tabStyle))
                    onRetrySync.Invoke();
            }
        }

        private static void DrawModalCard(Rect safeGui, float scale, string title, string body, GUIStyle btnStyle, params (string label, System.Action action)[] buttons)
        {
            float w = Mathf.Min(safeGui.width - 32f * scale, 350f * scale);
            float inset = 20f * scale;
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(28 * scale), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft, normal = { textColor = PhoneMenu.Gold }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17 * scale), wordWrap = true,
                alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white }
            };
            float bodyH = bodyStyle.CalcHeight(new GUIContent(body), w - 2 * inset);
            float h = (100f + 58f * buttons.Length) * scale + bodyH;
            var card = new Rect(safeGui.center.x - w / 2, safeGui.center.y - h / 2, w, h);
            AiBAGlassUiKit.DrawGlassPanel(card);
            PhoneMenu.Fill(new Rect(card.x + 18f * scale, card.y + 1f, card.width - 36f * scale, 2.5f * scale), PhoneMenu.Gold);
            float x = card.x + inset, width = w - 2 * inset;
            GUI.Label(new Rect(x, card.y + 14f * scale, width, 40f * scale), title, titleStyle);
            GUI.Label(new Rect(x, card.y + 58f * scale, width, bodyH), body, bodyStyle);
            float y = card.y + 80f * scale + bodyH;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (PhoneMenu.Button(new Rect(x, y, width, 50f * scale), buttons[i].label, btnStyle, i == 0))
                    buttons[i].action?.Invoke();
                y += 58f * scale;
            }
        }

        private static void DrawVenuePickerModal(
            Rect safeGui,
            float scale,
            VenuePresetManager venueManager,
            TrainingGymRackRushDriver liveDriver,
            System.Action onClose)
        {
            float w = Mathf.Min(safeGui.width - 24f * scale, 372f * scale);
            float h = Mathf.Min(safeGui.height - 48f * scale, 520f * scale);
            var card = new Rect(safeGui.center.x - w * 0.5f, safeGui.center.y - h * 0.5f, w, h);
            AiBAGlassUiKit.DrawGlassPanel(card);
            PhoneMenu.Fill(new Rect(card.x + 18f * scale, card.y + 1f, card.width - 36f * scale, 2.5f * scale), PhoneMenu.Gold);

            float inset = 14f * scale;
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(20f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = PhoneMenu.Gold }
            };
            GUI.Label(new Rect(card.x + inset, card.y + 10f * scale, w - inset * 2f - 64f * scale, 30f * scale),
                "Select Court (15 Venues)", titleStyle);
            if (AiBAGlassUiKit.DrawGlassButton(new Rect(card.xMax - inset - 58f * scale, card.y + 10f * scale, 58f * scale, 30f * scale),
                "Done", Mathf.RoundToInt(13f * scale), primary: true))
            {
                onClose?.Invoke();
                return;
            }

            VenuePresetKind[] all = (VenuePresetKind[])System.Enum.GetValues(typeof(VenuePresetKind));
            int cols = 3;
            int rows = Mathf.CeilToInt(all.Length / (float)cols);
            float gap = 8f * scale;
            float gridTop = card.y + 48f * scale;
            float gridH = h - 62f * scale;
            float cellW = (w - inset * 2f - gap * (cols - 1)) / cols;
            float cellH = Mathf.Min(82f * scale, (gridH - gap * (rows - 1)) / rows);

            var labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(10.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerCenter,
                wordWrap = true,
                padding = new RectOffset(3, 3, 2, 4),
                normal = { textColor = Color.white }
            };

            for (int i = 0; i < all.Length; i++)
            {
                VenuePresetKind kind = all[i];
                int r = i / cols;
                int c = i % cols;
                var cell = new Rect(card.x + inset + c * (cellW + gap), gridTop + r * (cellH + gap), cellW, cellH);
                bool selected = venueManager.ActiveVenue == kind;
                if (selected)
                {
                    PhoneMenu.Fill(new Rect(cell.x - 2f, cell.y - 2f, cell.width + 4f, cell.height + 4f), PhoneMenu.Gold);
                }
                GUI.DrawTexture(cell, AiBAGlassUiKit.GetVenueThumbnail(kind), ScaleMode.StretchToFill);
                GUI.Label(cell, ShortVenueName(kind), labelStyle);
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

        private static string ShortVenueName(VenuePresetKind kind) => kind switch
        {
            VenuePresetKind.Indoor => "Indoor Arena",
            VenuePresetKind.Theater90s => "90s Theater",
            VenuePresetKind.MedCliff => "LA Cliff",
            VenuePresetKind.TokyoRooftop => "Tokyo Roof",
            VenuePresetKind.ShonanCoast => "Shonan",
            VenuePresetKind.BeachSunset => "Vice Beach",
            VenuePresetKind.LunarCrater => "Lunar 1/6G",
            VenuePresetKind.RainyCourt => "Kyoto Rain",
            VenuePresetKind.ArcticSnow => "Aurora Snow",
            VenuePresetKind.SpanishQuarter => "Spain Clay",
            VenuePresetKind.ViceStreet => "Vice Street",
            VenuePresetKind.FlowerCourt => "Tianshan",
            VenuePresetKind.WalkingCastle => "Sky Castle",
            VenuePresetKind.Rainforest => "Rainforest",
            VenuePresetKind.ChristmasEve => "Xmas Eve",
            _ => kind.ToString()
        };
    }
}
