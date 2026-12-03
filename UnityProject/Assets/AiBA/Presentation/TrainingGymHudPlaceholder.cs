using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// UNI-01 safe-area HUD & touch charge placeholder.
    /// Demonstrates iPhone notch/home-indicator safe area, Rack Rush L1 header,
    /// 5-ball pip bar, hold-to-charge touch feedback, and camera/spot inspection toggles.
    /// </summary>
    public sealed class TrainingGymHudPlaceholder : MonoBehaviour
    {
        [SerializeField] private TrainingGymCameraRig cameraRig;

        private bool isCharging;
        private float charge01;
        private string lastTouchEvent = "Ready (Hold screen or Space to charge)";
        private float chargeRate = 1.15f;

        private void Awake()
        {
            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            }
        }

        private void Update()
        {
            bool pointerDown = Input.GetKeyDown(KeyCode.Space);
            bool pointerUp = Input.GetKeyUp(KeyCode.Space);
            bool pointerCancel = false;

            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                // Ignore touches in the top control strip where inspection buttons live.
                bool inPlayArea = t.position.y < Screen.height * 0.78f;
                if (inPlayArea)
                {
                    if (t.phase == TouchPhase.Began) pointerDown = true;
                    else if (t.phase == TouchPhase.Ended) pointerUp = true;
                    else if (t.phase == TouchPhase.Canceled) pointerCancel = true;
                }
            }

            if (pointerDown && !isCharging)
            {
                isCharging = true;
                charge01 = 0f;
                lastTouchEvent = "Charging...";
            }

            if (isCharging)
            {
                charge01 = Mathf.PingPong(charge01 + Time.deltaTime * chargeRate, 1f);
            }

            if (pointerCancel && isCharging)
            {
                isCharging = false;
                charge01 = 0f;
                lastTouchEvent = "Touch Canceled (Safe Reset)";
            }
            else if (pointerUp && isCharging)
            {
                float power = Mathf.Round(charge01 * 100f);
                isCharging = false;
                lastTouchEvent = $"Released @ {power:0}% power (Placeholder)";
            }
        }

        private void OnGUI()
        {
            Rect safe = Screen.safeArea;
            // Convert Unity bottom-left Screen.safeArea into IMGUI top-left rect.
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

            // Top safe-area bar: Rack Rush L1 | Timer | Score
            float topY = safeGui.y + pad;
            GUI.Label(new Rect(safeGui.x + pad, topY, 180 * scale, 26 * scale), "RACK RUSH · L1", headerStyle);
            GUI.Label(new Rect(safeGui.x + pad, topY + 20 * scale, 180 * scale, 22 * scale), "Target 0 / 20", subStyle);
            GUI.Label(new Rect(safeGui.x + safeGui.width * 0.5f - 70 * scale, topY, 140 * scale, 34 * scale), "30.0", timerStyle);

            var rightHeader = new GUIStyle(headerStyle) { alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(safeGui.xMax - pad - 150 * scale, topY, 150 * scale, 26 * scale), "0 PTS", rightHeader);

            // Inspection controls (Cam & Spot) inside safe area
            if (cameraRig != null)
            {
                float btnY = topY + 46 * scale;
                float btnW = 118 * scale;
                float btnH = 30 * scale;
                if (GUI.Button(new Rect(safeGui.x + pad, btnY, btnW, btnH), $"Cam: {cameraRig.ActivePreset}", btnStyle))
                {
                    cameraRig.CycleCameraPreset();
                }
                if (GUI.Button(new Rect(safeGui.x + pad + btnW + 8 * scale, btnY, btnW + 24 * scale, btnH), $"Spot: {cameraRig.ActiveSpotName}", btnStyle))
                {
                    cameraRig.NextSpot();
                }
            }

            // Bottom safe-area charge bar + 5-ball pip indicator
            float barW = Mathf.Min(safeGui.width - pad * 2f, 340f * scale);
            float barH = 18f * scale;
            float barX = safeGui.x + (safeGui.width - barW) * 0.5f;
            float barY = safeGui.yMax - pad - 56f * scale;

            GUI.Box(new Rect(barX, barY, barW, barH), GUIContent.none);
            Color prev = GUI.color;
            // Green sweet zone band (68%..80%)
            GUI.color = new Color(0.22f, 0.85f, 0.42f, 0.55f);
            GUI.DrawTexture(new Rect(barX + barW * 0.68f, barY + 2f, barW * 0.12f, barH - 4f), Texture2D.whiteTexture);
            // Active fill
            GUI.color = isCharging ? new Color(1f, 0.68f, 0.15f, 0.95f) : new Color(0.4f, 0.72f, 1f, 0.75f);
            GUI.DrawTexture(new Rect(barX + 2f, barY + 2f, (barW - 4f) * charge01, barH - 4f), Texture2D.whiteTexture);
            GUI.color = prev;

            GUI.Label(new Rect(barX, barY + barH + 6f * scale, barW, 24f * scale), lastTouchEvent, subStyle);
        }
    }
}
