using AiBA.Bootstrap;
using AiBA.Contracts;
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
            Color fill = primary ? Gold : new Color(0.15f, 0.21f, 0.28f);
            if (GUIUtility.hotControl != 0 && area.Contains(Event.current.mousePosition)) fill *= 0.85f;
            Fill(area, fill);
            var lettering = new GUIStyle(GUI.skin.label)
            {
                fontSize = style.fontSize, fontStyle = style.fontStyle,
                alignment = TextAnchor.MiddleCenter, padding = new RectOffset(),
                normal = { textColor = primary ? Panel : Color.white }
            };
            GUI.Label(area, label, lettering);
            return GUI.Button(area, GUIContent.none, GUIStyle.none);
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
            bool isPaused = session != null && !inMenu && !isResult && session.Current.paused;

            int level = session != null && !inMenu ? session.Current.level : 1;
            int totalScore = session != null && !inMenu ? session.Current.totalScore : 0;
            int levelScore = session != null && !inMenu ? session.LevelScore : 0;
            int levelTarget = session != null && !inMenu && session.LevelTarget > 0 ? session.LevelTarget : 20;
            float timerSec = session != null && !inMenu ? session.Current.remainingTicks / 60f : 30.0f;
            RackRushPhase phase = session != null && !inMenu ? session.Current.phase : RackRushPhase.Ready;

            bool motionSelected = visionGuide != null && visionGuide.Model.State != VisionSessionState.Off &&
                visionGuide.Model.State != VisionSessionState.TouchFallback && visionGuide.Model.State != VisionSessionState.PermissionDenied;
            // Top safe-area bar: Rack Rush Classic Level | Timer | Score + Pause button
            float topY = safeGui.y + pad;
            if (!inMenu && !isPaused && !isResult)
            {
                GUI.Label(new Rect(safeGui.x + pad, topY, 220 * scale, 26 * scale), $"RACK RUSH · L{level}", headerStyle);
                GUI.Label(new Rect(safeGui.x + pad, topY + 22 * scale, 155 * scale, 26 * scale),
                    $"Level {levelScore} / {levelTarget}", subStyle);
                GUI.Label(new Rect(safeGui.x + safeGui.width * 0.5f - 70 * scale, topY, 140 * scale, 34 * scale),
                    $"{timerSec:F1}", timerStyle);

                float pauseBtnW = 48 * scale;
                var rightHeader = new GUIStyle(headerStyle) { alignment = TextAnchor.UpperRight };
                GUI.Label(new Rect(safeGui.xMax - pad - pauseBtnW - 120 * scale, topY, 114 * scale, 26 * scale),
                    $"{totalScore} PTS", rightHeader);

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
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 134 * scale, 48 * scale), $"Cam: {cameraRig.ActivePreset}", btnStyle))
                        cameraRig.CycleCameraPreset();
                    leftX += 142 * scale;
                }
                if (audioHaptics != null)
                {
                    if (PhoneMenu.Button(new Rect(leftX, btnY, 96 * scale, 48 * scale), audioHaptics.IsMuted ? "Muted" : "Sound", btnStyle))
                        audioHaptics.ToggleMute();
                }
            }
            else if (inMenu && audioHaptics != null)
            {
                if (PhoneMenu.Button(new Rect(safeGui.x + pad, safeGui.y + 14f * scale, 108 * scale, 48 * scale), audioHaptics.IsMuted ? "Muted" : "Sound", btnStyle))
                    audioHaptics.ToggleMute();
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

                // 5-ball rack pip indicator (remaining rack stock + currently held ball)
                int rackStock = Mathf.Clamp(session.RackStock, 0, 5);
                int totalLeft = Mathf.Clamp(rackStock + (session.HasHeldBall ? 1 : 0), 0, 5);
                float pipSize = 14f * scale;
                float pipGap = 8f * scale;
                float pipsTotalW = 5 * pipSize + 4 * pipGap;
                float pipStartX = safeGui.x + (safeGui.width - pipsTotalW) * 0.5f;
                float pipY = barY - pipSize - 10f * scale;
                Color prevColor = GUI.color;
                for (int i = 0; i < 5; i++)
                {
                    bool available = i >= (5 - totalLeft);
                    bool moneyBall = i == 4;
                    GUI.color = available
                        ? (moneyBall ? new Color(1f, 0.84f, 0.22f, 1f) : new Color(0.95f, 0.45f, 0.14f, 1f))
                        : new Color(0.35f, 0.37f, 0.42f, 0.45f);
                    GUI.DrawTexture(new Rect(pipStartX + i * (pipSize + pipGap), pipY, pipSize, pipSize), Texture2D.whiteTexture);
                }

                // Power meter driven by live C# session.Charge01 (0..1), honoring PowerMeterVisible
                if (session.PowerMeterVisible)
                {
                    float power01 = Mathf.Clamp01((float)session.Charge01);
                    bool charging = phase == RackRushPhase.Charging;
                    GUI.color = Color.white;
                    GUI.Box(new Rect(barX, barY, barW, barH), GUIContent.none);
                    // Green sweet zone centered at 74% (Classic Normal indoor top-of-key)
                    GUI.color = new Color(0.22f, 0.85f, 0.42f, 0.55f);
                    GUI.DrawTexture(new Rect(barX + barW * 0.68f, barY + 2f, barW * 0.12f, barH - 4f), Texture2D.whiteTexture);
                    GUI.color = charging ? new Color(1f, 0.68f, 0.15f, 0.95f) : new Color(0.4f, 0.72f, 1f, 0.75f);
                    GUI.DrawTexture(new Rect(barX + 2f, barY + 2f, (barW - 4f) * power01, barH - 4f), Texture2D.whiteTexture);
                }
                GUI.color = prevColor;

                string statusLine = !session.HasHeldBall
                    ? $"Waiting for Ball · Rack Stock: {rackStock}"
                    : (phase == RackRushPhase.Charging
                        ? $"Charging {session.Charge01 * 100.0:F0}% · Release in Green Zone"
                        : (motionSelected ? "Both hands in yellow to charge" : $"Rack Stock: {rackStock} · Hold screen to shoot"));
                var statusRect = new Rect(barX, barY + barH + 6f * scale, barW, 27f * scale);
                PhoneMenu.Fill(statusRect, new Color(0.03f, 0.05f, 0.08f, 0.85f));
                GUI.Label(statusRect, statusLine, subStyle);
            }

            // Start Menu Overlay
            if (inMenu && liveDriver != null)
            {
                var persistence = PersistenceLeaderboardBridge.Current;
                var profile = persistence.GetProfile();
                string envTag = persistence.IsTestBuild ? $" [{persistence.ActiveEnvironment.ToString().ToUpperInvariant()}]" : "";
                string recordLine = profile.totalRuns > 0
                    ? $"\nBest: {profile.bestRackRushScore} PTS · Runs: {profile.totalRuns}{envTag}"
                    : $"\nLocal Profile Ready{envTag}";
                string menuBody = (motionSelected
                    ? "Motion camera selected\nBoth hands in yellow to charge."
                    : "Indoor · Top of the key\nHold the screen, then release.") + recordLine;
                var start = ("Start Rack Rush", (System.Action)liveDriver.StartInteractiveRun);
                if (profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null)
                    DrawModalCard(safeGui, scale, "RACK RUSH", menuBody + $"\nPending scores: {profile.pendingRetryCount}", btnStyle,
                        start, ("Retry Score Sync", liveDriver.RetryScoreSync));
                else DrawModalCard(safeGui, scale, "RACK RUSH", menuBody, btnStyle, start);
            }
            // Pause Overlay
            else if (isPaused && liveDriver != null && commandAdapter != null)
            {
                DrawModalCard(safeGui, scale, "PAUSED", $"Score: {totalScore} PTS  |  Time: {timerSec:F1}s", btnStyle,
                    ("Resume", () => commandAdapter.RequestResume()),
                    ("Retry Run", () => liveDriver.RetryInteractiveRun()),
                    ("Quit to Menu", () => liveDriver.QuitToMenu()));
            }
            // Result page and replay export.
            else if (isResult && liveDriver != null && session != null)
            {
                var persistence = PersistenceLeaderboardBridge.Current;
                var lastSyncReceipt = liveDriver.LastSyncReceipt;
                bool passed = session.LevelResults.Count > 0 && session.LevelResults[session.LevelResults.Count - 1].Passed;
                float acc = session.Attempts > 0 ? (session.Makes * 100f) / session.Attempts : 0f;
                string title = passed ? "LEVEL CLEAR" : "RUN COMPLETE";
                var profile = persistence.GetProfile();
                string syncNote = profile.pendingRetryCount == 0 && lastSyncReceipt.state == SubmissionSyncState.OfflineQueued
                    ? $"\nBest: {profile.bestRackRushScore} PTS · Score synced."
                    : (!string.IsNullOrEmpty(lastSyncReceipt.message)
                        ? $"\nBest: {profile.bestRackRushScore} PTS · {lastSyncReceipt.message}" : "");
                string replayStatus = replayBridge == null ? "" : string.IsNullOrEmpty(replayBridge.LastExportStatus)
                    ? replayBridge.ReplayAvailabilityNote : replayBridge.LastExportStatus;
                string replayNote = string.IsNullOrEmpty(replayStatus) ? "" : $"\n{replayStatus}";
                string summary = $"Final Score: {totalScore} PTS (Target {levelTarget})\nMade: {session.Makes} / {session.Attempts} ({acc:F0}%){syncNote}{replayNote}";
                var buttons = new System.Collections.Generic.List<(string label, System.Action action)>();
                if (replayBridge != null && replayBridge.ShowReplayAction)
                {
                    buttons.Add((replayBridge.ReplayActionLabel, () => replayBridge.ReplayAction(Camera.main, presenter?.FlightBallTransform)));
                    if (replayBridge.CanToggleCameraPip) buttons.Add((replayBridge.PipToggleLabel, replayBridge.ToggleCameraPip));
                }
                if ((profile.pendingRetryCount > 0 && PersistenceLeaderboardBridge.LocalWorkerUrl != null) ||
                    lastSyncReceipt.state == SubmissionSyncState.Failed)
                {
                    buttons.Add(("Retry Score Sync", liveDriver.RetryScoreSync));
                }
                buttons.Add(("Retry Run", () => { replayBridge?.CancelExport(); liveDriver.RetryInteractiveRun(); }));
                buttons.Add(("Back to Menu", () => { replayBridge?.CancelExport(); liveDriver.QuitToMenu(); }));
                DrawModalCard(safeGui, scale, title, summary, btnStyle, buttons.ToArray());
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
            PhoneMenu.Fill(card, PhoneMenu.Panel);
            PhoneMenu.Fill(new Rect(card.x, card.y, card.width, 3f * scale), PhoneMenu.Gold);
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
    }
}
