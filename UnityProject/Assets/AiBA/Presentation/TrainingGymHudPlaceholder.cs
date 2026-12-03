using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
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

            float pad = Mathf.Max(12f, safeGui.width * 0.03f);
            float scale = Mathf.Clamp(safeGui.width / 430f, 0.85f, 1.5f);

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
                fontSize = Mathf.RoundToInt(12 * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f) }
            };
            var btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(12 * scale),
                fontStyle = FontStyle.Bold
            };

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

            // Top safe-area bar: Rack Rush Classic Level | Timer | Score + Pause button
            float topY = safeGui.y + pad;
            GUI.Label(new Rect(safeGui.x + pad, topY, 220 * scale, 26 * scale), $"RACK RUSH · L{level}", headerStyle);
            GUI.Label(new Rect(safeGui.x + pad, topY + 20 * scale, 220 * scale, 22 * scale),
                $"Level {levelScore} / {levelTarget} · {phase}", subStyle);
            GUI.Label(new Rect(safeGui.x + safeGui.width * 0.5f - 70 * scale, topY, 140 * scale, 34 * scale),
                $"{timerSec:F1}", timerStyle);

            float pauseBtnW = 36 * scale;
            var rightHeader = new GUIStyle(headerStyle) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(safeGui.xMax - pad - pauseBtnW - 120 * scale, topY, 114 * scale, 26 * scale),
                $"{totalScore} PTS", rightHeader);

            if (!inMenu && !isResult && commandAdapter != null)
            {
                if (GUI.Button(new Rect(safeGui.xMax - pad - pauseBtnW, topY, pauseBtnW, 28 * scale), isPaused ? ">" : "||", btnStyle))
                {
                    if (isPaused) commandAdapter.RequestResume();
                    else commandAdapter.RequestPause();
                }
            }

            // Camera & Motion Guide toggles inside top safe area
            if (!inMenu && !isResult)
            {
                float btnY = topY + 46 * scale;
                float cx = safeGui.x + pad;
                if (cameraRig != null)
                {
                    if (GUI.Button(new Rect(cx, btnY, 104 * scale, 28 * scale), $"Cam: {cameraRig.ActivePreset}", btnStyle))
                    {
                        cameraRig.CycleCameraPreset();
                    }
                    cx += 110 * scale;
                }
                if (visionGuide != null)
                {
                    string mLabel = visionGuide.Model.State == VisionSessionState.Off ? "Motion: Off" : $"Motion: {visionGuide.Model.State}";
                    if (GUI.Button(new Rect(cx, btnY, 134 * scale, 28 * scale), mLabel, btnStyle))
                    {
                        var next = (VisionSessionState)(((int)visionGuide.Model.State + 1) % 7);
                        visionGuide.ApplyNativeSample(new VisionTelemetrySample
                        {
                            state = next,
                            motionPhase = VisionMotionPhase.Ready,
                            trackingConfidence01 = next == VisionSessionState.TrackingActive ? 0.92f : 0f,
                            calibrationProgress01 = next == VisionSessionState.Calibrating ? 0.65f : 0f
                        });
                    }
                }
            }

            // Event banner (SWISH! +2 PTS / MISS)
            if (presenter != null && !inMenu && presenter.BannerRemainingSeconds > 0f && !string.IsNullOrEmpty(presenter.LastEventBanner))
            {
                var bannerStyle = new GUIStyle(timerStyle)
                {
                    fontSize = Mathf.RoundToInt(22 * scale),
                    normal = { textColor = presenter.LastShotMade ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.45f, 0.35f) }
                };
                GUI.Label(new Rect(safeGui.x, topY + 84 * scale, safeGui.width, 36 * scale), presenter.LastEventBanner, bannerStyle);
            }

            // Bottom safe-area: live RackStock 5-ball pips + Power meter + status line
            if (!inMenu && !isResult && session != null)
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
                        : $"Rack Stock: {rackStock} · Hold Screen or Space to Shoot");
                GUI.Label(new Rect(barX, barY + barH + 6f * scale, barW, 24f * scale), statusLine, subStyle);
            }

            // Start Menu Overlay
            if (inMenu && liveDriver != null)
            {
                DrawModalCard(safeGui, scale, "aiBA · RACK RUSH", "Indoor Top of Key · Classic\nHold Screen / Space to Charge & Release", btnStyle,
                    ("Start Rack Rush", () => liveDriver.StartInteractiveRun()));
            }
            // Pause Overlay
            else if (isPaused && liveDriver != null && commandAdapter != null)
            {
                DrawModalCard(safeGui, scale, "PAUSED", $"Score: {totalScore} PTS  |  Time: {timerSec:F1}s", btnStyle,
                    ("Resume", () => commandAdapter.RequestResume()),
                    ("Retry Run", () => liveDriver.RetryInteractiveRun()),
                    ("Quit to Menu", () => liveDriver.QuitToMenu()));
            }
            // Result Page Overlay (with UNI-05 Replay Export & PIP privacy toggle)
            else if (isResult && liveDriver != null && session != null)
            {
                bool passed = session.LevelResults.Count > 0 && session.LevelResults[session.LevelResults.Count - 1].Passed;
                float acc = session.Attempts > 0 ? (session.Makes * 100f) / session.Attempts : 0f;
                string title = passed ? "LEVEL CLEAR" : "RUN COMPLETE";
                string replayNote = replayBridge != null && !string.IsNullOrEmpty(replayBridge.LastExportStatus)
                    ? $"\n{replayBridge.LastExportStatus}"
                    : "";
                string summary = $"Final Score: {totalScore} PTS (Target {levelTarget})\nMade: {session.Makes} / {session.Attempts} ({acc:F0}%){replayNote}";
                string pipLabel = replayBridge != null && replayBridge.IncludeCameraPipInExport ? "Export PIP: ON" : "Export PIP: OFF (Skeleton Only)";
                DrawModalCard(safeGui, scale, title, summary, btnStyle,
                    (pipLabel, () => { if (replayBridge != null) replayBridge.IncludeCameraPipInExport = !replayBridge.IncludeCameraPipInExport; }),
                    ("Export Replay", () => { if (replayBridge != null) replayBridge.TriggerExport(Camera.main, presenter != null ? presenter.FlightBallTransform : null); }),
                    ("Retry (New Run)", () => liveDriver.RetryInteractiveRun()),
                    ("Back to Menu", () => liveDriver.QuitToMenu()));
            }
        }

        private static void DrawModalCard(Rect safeGui, float scale, string title, string body, GUIStyle btnStyle, params (string label, System.Action action)[] buttons)
        {
            float w = Mathf.Min(safeGui.width - 32f, 310f * scale);
            float h = (134f + buttons.Length * 40f) * scale;
            Rect card = new Rect(safeGui.x + (safeGui.width - w) * 0.5f, safeGui.y + (safeGui.height - h) * 0.5f, w, h);

            GUI.Box(card, GUIContent.none);
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(20 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.85f, 0.28f) }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13 * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            GUI.Label(new Rect(card.x + 12, card.y + 14 * scale, card.width - 24, 30 * scale), title, titleStyle);
            GUI.Label(new Rect(card.x + 12, card.y + 48 * scale, card.width - 24, 52 * scale), body, bodyStyle);

            float y = card.y + 108 * scale;
            foreach (var (label, action) in buttons)
            {
                if (GUI.Button(new Rect(card.x + 24 * scale, y, card.width - 48 * scale, 32 * scale), label, btnStyle))
                {
                    action?.Invoke();
                }
                y += 38 * scale;
            }
        }
    }
}
