using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// UNI-04 motion-control onboarding, calibration, tracking-loss auto-expand,
    /// 16x96 collapsible side strip, and touch-fallback UI.
    /// Accepts sample telemetry today and NAT-01 native Vision telemetry once wired.
    /// </summary>
    public sealed class VisionGuideController : MonoBehaviour
    {
        [SerializeField] private bool showDemoSwitcherInEditor = true;

        public VisionStateModel Model { get; } = new VisionStateModel();

        public void ApplyNativeSample(VisionTelemetrySample sample)
        {
            Model.ApplySample(sample);
        }

        public void SwitchToTouchFallback()
        {
            Model.TriggerTouchFallback("Switched to Touch Controls (Ready)");
        }

        public void SetCollapsed(bool collapsed)
        {
            Model.SetCollapsedPreference(collapsed);
        }

        private void OnGUI()
        {
            if (Model.State == VisionSessionState.Off && !showDemoSwitcherInEditor) return;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(safe.x, Screen.height - (safe.y + safe.height), safe.width, safe.height);
            float scale = Mathf.Clamp(safeGui.width / 430f, 0.85f, 1.4f);

            if (Model.IsPanelCollapsed)
            {
                DrawCollapsedStrip(safeGui, scale);
                return;
            }

            if (Model.State == VisionSessionState.Off)
            {
                return;
            }

            // Expanded vision guide card inside left-middle safe area
            float w = Mathf.Min(safeGui.width - 28f, 236f * scale);
            float h = 156f * scale;
            Rect card = new Rect(safeGui.x + 12f, safeGui.y + 96f * scale, w, h);
            GUI.Box(card, GUIContent.none);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13 * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = PhaseColor(Model.MotionPhase, Model.State) }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11 * scale),
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            var btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(11 * scale),
                fontStyle = FontStyle.Bold
            };

            GUI.Label(new Rect(card.x + 10, card.y + 8 * scale, card.width - 52 * scale, 22 * scale),
                $"MOTION · {Model.State}", titleStyle);

            // Collapse button (allowed only when TrackingActive and not force-expanded)
            if (Model.State == VisionSessionState.TrackingActive && !Model.IsForceExpanded)
            {
                if (GUI.Button(new Rect(card.xMax - 36 * scale, card.y + 6 * scale, 28 * scale, 22 * scale), "v", btnStyle))
                {
                    Model.SetCollapsedPreference(true);
                }
            }

            GUI.Label(new Rect(card.x + 10, card.y + 34 * scale, card.width - 20, 42 * scale), Model.GuidanceBanner, bodyStyle);

            // Progress / Tracking confidence meter
            float meterVal = Model.State == VisionSessionState.Calibrating
                ? Model.CalibrationProgress01
                : Model.TrackingConfidence01;
            Rect bar = new Rect(card.x + 10, card.y + 82 * scale, card.width - 20, 12 * scale);
            Color prev = GUI.color;
            GUI.Box(bar, GUIContent.none);
            GUI.color = PhaseColor(Model.MotionPhase, Model.State);
            GUI.DrawTexture(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * meterVal, bar.height - 4), Texture2D.whiteTexture);
            GUI.color = prev;

            // Touch fallback button on PermissionDenied / TrackingLost / Calibrating
            if (Model.State == VisionSessionState.PermissionDenied ||
                Model.State == VisionSessionState.TrackingLost ||
                Model.State == VisionSessionState.Calibrating)
            {
                if (GUI.Button(new Rect(card.x + 10, card.y + 106 * scale, card.width - 20, 30 * scale), "Use Touch Fallback", btnStyle))
                {
                    SwitchToTouchFallback();
                }
            }
            else if (Model.State == VisionSessionState.TouchFallback)
            {
                if (GUI.Button(new Rect(card.x + 10, card.y + 106 * scale, card.width - 20, 30 * scale), "Retry Motion Camera", btnStyle))
                {
                    Model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.Initializing });
                }
            }
        }

        private void DrawCollapsedStrip(Rect safeGui, float scale)
        {
            // Compact 16x96 left-edge tracking indicator strip (cyan -> yellow -> green)
            float w = 16f * scale;
            float h = 96f * scale;
            Rect strip = new Rect(safeGui.x + 8f, safeGui.y + 110f * scale, w, h);
            GUI.Box(strip, GUIContent.none);

            float fillH = (strip.height - 4f) * Mathf.Clamp01(Model.TrackingConfidence01);
            Color prev = GUI.color;
            GUI.color = PhaseColor(Model.MotionPhase, Model.State);
            GUI.DrawTexture(new Rect(strip.x + 2f, strip.yMax - 2f - fillH, strip.width - 4f, fillH), Texture2D.whiteTexture);
            GUI.color = prev;

            if (GUI.Button(strip, GUIContent.none, GUIStyle.none))
            {
                Model.SetCollapsedPreference(false);
            }
        }

        private static Color PhaseColor(VisionMotionPhase phase, VisionSessionState state)
        {
            if (state == VisionSessionState.PermissionDenied || state == VisionSessionState.TrackingLost)
                return new Color(1f, 0.36f, 0.32f, 1f);
            if (state == VisionSessionState.TouchFallback)
                return new Color(0.68f, 0.78f, 0.96f, 1f);
            return phase switch
            {
                VisionMotionPhase.Charging => new Color(1f, 0.84f, 0.22f, 1f),
                VisionMotionPhase.Release => new Color(0.28f, 0.92f, 0.48f, 1f),
                _ => new Color(0.24f, 0.86f, 0.96f, 1f)
            };
        }
    }
}
