using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// UNI-03 safe-area HUD, Pause overlay, and Result page.
    /// Connects to RackRushScenePresenter, RackRushCommandAdapter, and RackRushSampleSessionDriver
    /// (while keeping UNI-02 Replay Sample intact).
    /// </summary>
    public sealed class TrainingGymHudPlaceholder : MonoBehaviour
    {
        [SerializeField] private TrainingGymCameraRig cameraRig;
        [SerializeField] private RackRushScenePresenter presenter;
        [SerializeField] private RackRushSampleReplayer replayer;
        [SerializeField] private RackRushCommandAdapter commandAdapter;
        [SerializeField] private RackRushSampleSessionDriver sessionDriver;

        private void Awake()
        {
            if (cameraRig == null) cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (presenter == null) presenter = FindFirstObjectByType<RackRushScenePresenter>();
            if (replayer == null) replayer = FindFirstObjectByType<RackRushSampleReplayer>();
            if (commandAdapter == null) commandAdapter = FindFirstObjectByType<RackRushCommandAdapter>();
            if (sessionDriver == null) sessionDriver = FindFirstObjectByType<RackRushSampleSessionDriver>();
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

            int level = presenter != null ? presenter.Level : 1;
            int score = presenter != null ? presenter.TotalScore : 0;
            float timerSec = presenter != null ? presenter.RemainingSeconds : 30.0f;
            RackRushPhase phase = presenter != null && presenter.HasSnapshot ? presenter.Phase : RackRushPhase.Ready;
            bool interactive = sessionDriver != null && sessionDriver.InteractiveModeActive;
            bool inMenu = sessionDriver != null && sessionDriver.IsInMenu;
            bool isPaused = sessionDriver != null && sessionDriver.IsPaused;
            bool isResult = sessionDriver != null && sessionDriver.IsResultVisible;

            // Top safe-area bar: Rack Rush Level | Timer | Score + Pause button
            float topY = safeGui.y + pad;
            GUI.Label(new Rect(safeGui.x + pad, topY, 210 * scale, 26 * scale), $"RACK RUSH · L{level}", headerStyle);
            GUI.Label(new Rect(safeGui.x + pad, topY + 20 * scale, 210 * scale, 22 * scale), $"Target {score} / 20 · {phase}", subStyle);
            GUI.Label(new Rect(safeGui.x + safeGui.width * 0.5f - 70 * scale, topY, 140 * scale, 34 * scale), $"{timerSec:F1}", timerStyle);

            float pauseBtnW = 36 * scale;
            var rightHeader = new GUIStyle(headerStyle) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(safeGui.xMax - pad - pauseBtnW - 120 * scale, topY, 114 * scale, 26 * scale), $"{score} PTS", rightHeader);

            if (interactive && !isResult && commandAdapter != null)
            {
                if (GUI.Button(new Rect(safeGui.xMax - pad - pauseBtnW, topY, pauseBtnW, 28 * scale), isPaused ? ">" : "||", btnStyle))
                {
                    if (isPaused) commandAdapter.RequestResume();
                    else commandAdapter.RequestPause();
                }
            }

            // Inspection & session controls inside safe area
            float btnY = topY + 46 * scale;
            float btnH = 28 * scale;
            float cx = safeGui.x + pad;

            if (sessionDriver != null && !interactive && !inMenu)
            {
                if (GUI.Button(new Rect(cx, btnY, 108 * scale, btnH), "Start Play", btnStyle))
                {
                    sessionDriver.StartInteractiveRun();
                }
                cx += 114 * scale;
            }
            if (cameraRig != null)
            {
                if (GUI.Button(new Rect(cx, btnY, 96 * scale, btnH), $"Cam: {cameraRig.ActivePreset}", btnStyle))
                {
                    cameraRig.CycleCameraPreset();
                }
                cx += 102 * scale;
                if (GUI.Button(new Rect(cx, btnY, 108 * scale, btnH), $"Spot: {cameraRig.ActiveSpotName}", btnStyle))
                {
                    cameraRig.NextSpot();
                }
                cx += 114 * scale;
            }
            if (replayer != null && !interactive)
            {
                if (GUI.Button(new Rect(cx, btnY, 102 * scale, btnH), "Replay Sample", btnStyle))
                {
                    replayer.StartReplay();
                }
            }

            // Event banner (SWISH! +2 PTS)
            if (presenter != null && presenter.BannerRemainingSeconds > 0f && !string.IsNullOrEmpty(presenter.LastEventBanner))
            {
                var bannerStyle = new GUIStyle(timerStyle)
                {
                    fontSize = Mathf.RoundToInt(22 * scale),
                    normal = { textColor = new Color(0.35f, 1f, 0.55f) }
                };
                GUI.Label(new Rect(safeGui.x, topY + 84 * scale, safeGui.width, 36 * scale), presenter.LastEventBanner, bannerStyle);
            }

            // Bottom safe-area: 5-ball rack pips + charge bar + waiting-for-ball status
            if (!inMenu && !isResult)
            {
                float barW = Mathf.Min(safeGui.width - pad * 2f, 340f * scale);
                float barH = 18f * scale;
                float barX = safeGui.x + (safeGui.width - barW) * 0.5f;
                float barY = safeGui.yMax - pad - 56f * scale;

                // 5-ball rack pip bar (4 orange + 1 gold money ball)
                int ballsLeft = sessionDriver != null ? sessionDriver.BallsRemainingInRack : 5;
                float pipSize = 14f * scale;
                float pipGap = 8f * scale;
                float pipsTotalW = 5 * pipSize + 4 * pipGap;
                float pipStartX = safeGui.x + (safeGui.width - pipsTotalW) * 0.5f;
                float pipY = barY - pipSize - 10f * scale;
                Color prevColor = GUI.color;
                for (int i = 0; i < 5; i++)
                {
                    bool available = i >= (5 - ballsLeft);
                    bool moneyBall = i == 4;
                    GUI.color = available
                        ? (moneyBall ? new Color(1f, 0.84f, 0.22f, 1f) : new Color(0.95f, 0.45f, 0.14f, 1f))
                        : new Color(0.35f, 0.37f, 0.42f, 0.45f);
                    GUI.DrawTexture(new Rect(pipStartX + i * (pipSize + pipGap), pipY, pipSize, pipSize), Texture2D.whiteTexture);
                }

                // Charge bar + green sweet zone
                float charge = sessionDriver != null ? sessionDriver.Charge01 : 0f;
                bool charging = phase == RackRushPhase.Charging;
                GUI.color = Color.white;
                GUI.Box(new Rect(barX, barY, barW, barH), GUIContent.none);
                GUI.color = new Color(0.22f, 0.85f, 0.42f, 0.55f);
                GUI.DrawTexture(new Rect(barX + barW * 0.68f, barY + 2f, barW * 0.12f, barH - 4f), Texture2D.whiteTexture);
                GUI.color = charging ? new Color(1f, 0.68f, 0.15f, 0.95f) : new Color(0.4f, 0.72f, 1f, 0.75f);
                GUI.DrawTexture(new Rect(barX + 2f, barY + 2f, (barW - 4f) * charge, barH - 4f), Texture2D.whiteTexture);
                GUI.color = prevColor;

                string statusLine = sessionDriver != null
                    ? (phase == RackRushPhase.WaitingForBall
                        ? $"Feeding Next Ball... {sessionDriver.FeedRemainingSeconds:F1}s"
                        : sessionDriver.StatusMessage)
                    : "Hold Screen or Space to Charge · Drag Away to Cancel";
                GUI.Label(new Rect(barX, barY + barH + 6f * scale, barW, 24f * scale), statusLine, subStyle);
            }

            // Start Menu Overlay
            if (inMenu && sessionDriver != null)
            {
                DrawModalCard(safeGui, scale, "aiBA · RACK RUSH", "Training Gym · Level 1", btnStyle,
                    ("Start Rack Rush", () => sessionDriver.StartInteractiveRun()),
                    ("Replay Sample", () => { if (replayer != null) replayer.StartReplay(); }));
            }
            // Pause Overlay
            else if (isPaused && sessionDriver != null && commandAdapter != null)
            {
                DrawModalCard(safeGui, scale, "PAUSED", $"Score: {score} PTS  |  Time: {timerSec:F1}s", btnStyle,
                    ("Resume", () => commandAdapter.RequestResume()),
                    ("Retry Run", () => sessionDriver.RetryInteractiveRun()),
                    ("Quit to Menu", () => sessionDriver.QuitToMenu()));
            }
            // Result Page Overlay
            else if (isResult && sessionDriver != null)
            {
                string summary = $"Final Score: {score} PTS\nMade: {sessionDriver.ShotsMade} / {sessionDriver.ShotsAttempted} ({sessionDriver.AccuracyPercent:F0}%)";
                DrawModalCard(safeGui, scale, "RUN COMPLETE", summary, btnStyle,
                    ("Retry (New Run)", () => sessionDriver.RetryInteractiveRun()),
                    ("Back to Menu", () => sessionDriver.QuitToMenu()));
            }
        }

        private static void DrawModalCard(Rect safeGui, float scale, string title, string body, GUIStyle btnStyle, params (string label, System.Action action)[] buttons)
        {
            float w = Mathf.Min(safeGui.width - 32f, 300f * scale);
            float h = (128f + buttons.Length * 40f) * scale;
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
            GUI.Label(new Rect(card.x + 12, card.y + 48 * scale, card.width - 24, 48 * scale), body, bodyStyle);

            float y = card.y + 104 * scale;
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
