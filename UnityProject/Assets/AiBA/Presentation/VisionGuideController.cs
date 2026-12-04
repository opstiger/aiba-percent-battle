using System;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// UNI-04 motion-control onboarding, calibration, tracking-loss auto-expand,
    /// 16x96 collapsible side strip, and touch-fallback UI.
    /// Displays the live camera and the same gesture boundaries used by the motion input.
    /// </summary>
    public sealed class VisionGuideController : MonoBehaviour
    {
        public event Action MotionRequested;
        public event Action TouchRequested;

        private Texture2D preview;
        private bool hasPoseGuide;
        private Rect chargeZone;
        private float releaseLine;
        private Vector2? leftWrist, rightWrist;

        public void SetPreview(Texture2D texture) => preview = texture;

        public void SetPoseGuide(Rect chargeArea, float releaseHeight, Vector2? left, Vector2? right)
        {
            hasPoseGuide = true;
            chargeZone = chargeArea;
            releaseLine = Mathf.Clamp01(releaseHeight);
            leftWrist = left;
            rightWrist = right;
        }

        public void ClearPoseGuide() => hasPoseGuide = false;

        public VisionStateModel Model { get; } = new VisionStateModel();

        public void ApplyNativeSample(VisionTelemetrySample sample)
        {
            Model.ApplySample(sample);
        }

        public void SwitchToTouchFallback()
        {
            TouchRequested?.Invoke();
            Model.TriggerTouchFallback("Switched to Touch Controls (Ready)");
        }

        public void SetCollapsed(bool collapsed)
        {
            Model.SetCollapsedPreference(collapsed);
        }

        private Rect ToggleBounds(Rect safe, float scale) =>
            new Rect(safe.xMax - 140f * scale, safe.y + 52f * scale, 128f * scale, 30f * scale);

        private Rect CardBounds(Rect safe, float scale)
        {
            if (preview == null)
                return new Rect(safe.x + 12f, safe.y + 96f * scale, Mathf.Min(safe.width - 28f, 236f * scale), 156f * scale);
            float width = Mathf.Min(safe.width * 0.48f, 248f * scale);
            float imageHeight = (width - 16f * scale) * preview.height / preview.width;
            return new Rect(safe.x + 12f, safe.y + 96f * scale, width, imageHeight + 86f * scale);
        }

        private Rect StripBounds(Rect safe, float scale) =>
            new Rect(safe.x + 8f, safe.y + 110f * scale, 16f * scale, 96f * scale);

        private Rect SafeBounds()
        {
            Rect safe = Screen.safeArea;
            return new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
        }

        public bool ContainsTouch(Vector2 screenPoint)
        {
            if (MotionRequested == null) return false;
            Rect safe = SafeBounds();
            float scale = Mathf.Clamp(safe.width / 430f, 0.85f, 1.4f);
            var point = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
            if (ToggleBounds(safe, scale).Contains(point)) return true;
            if (Model.State == VisionSessionState.Off || Model.State == VisionSessionState.TouchFallback) return false;
            return (Model.IsPanelCollapsed ? StripBounds(safe, scale) : CardBounds(safe, scale)).Contains(point);
        }

        private void OnGUI()
        {
            Rect safe = SafeBounds();
            float scale = Mathf.Clamp(safe.width / 430f, 0.85f, 1.4f);
            bool touchMode = Model.State == VisionSessionState.Off ||
                Model.State == VisionSessionState.TouchFallback ||
                Model.State == VisionSessionState.PermissionDenied;
            if (MotionRequested != null &&
                GUI.Button(ToggleBounds(safe, scale), touchMode ? "Motion Camera" : "Use Touch"))
            {
                if (touchMode) MotionRequested.Invoke();
                else SwitchToTouchFallback();
            }

            if (Model.IsPanelCollapsed)
            {
                DrawCollapsedStrip(safe, scale);
                return;
            }

            if (Model.State == VisionSessionState.Off || Model.State == VisionSessionState.TouchFallback) return;

            Rect card = CardBounds(safe, scale);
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

            string phaseLabel = Model.State switch
            {
                VisionSessionState.Initializing => "Starting camera…",
                VisionSessionState.PermissionDenied => "Camera access needed",
                VisionSessionState.TrackingLost => "Step into frame",
                VisionSessionState.Calibrating => "Finding your hands…",
                _ => Model.MotionPhase switch
                {
                    VisionMotionPhase.Charging => "Charging · Lift to shoot",
                    VisionMotionPhase.Release => "Shot released",
                    _ => "Ready · Hold low"
                }
            };
            GUI.Label(new Rect(card.x + 8f * scale, card.y + 8 * scale, card.width - 43 * scale, 22 * scale),
                phaseLabel, titleStyle);

            // Collapse button (allowed only when TrackingActive and not force-expanded)
            if (Model.State == VisionSessionState.TrackingActive && !Model.IsForceExpanded)
            {
                if (GUI.Button(new Rect(card.xMax - 36 * scale, card.y + 6 * scale, 28 * scale, 22 * scale), "v", btnStyle))
                {
                    Model.SetCollapsedPreference(true);
                }
            }

            if (preview != null)
            {
                DrawCameraPreview(card, scale, bodyStyle);
                return;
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
                    if (MotionRequested != null) MotionRequested.Invoke();
                    else Model.ApplySample(new VisionTelemetrySample { state = VisionSessionState.Initializing });
                }
            }
        }

        private void DrawCameraPreview(Rect card, float scale, GUIStyle label)
        {
            var image = new Rect(card.x + 8f * scale, card.y + 32f * scale,
                card.width - 16f * scale, card.height - 86f * scale);
            GUI.DrawTexture(image, preview, ScaleMode.StretchToFill);
            if (hasPoseGuide)
            {
                var pocket = new Rect(image.x + image.width * chargeZone.x, image.y + image.height * chargeZone.y,
                    image.width * chargeZone.width, image.height * chargeZone.height);
                var fire = new Rect(image.x, image.y, image.width, image.height * releaseLine);
                float line = Mathf.Max(2f, scale * 2f);
                var yellow = new Color(1f, 0.78f, 0.20f);
                var green = new Color(0.28f, 0.92f, 0.48f);
                Shade(pocket, new Color(yellow.r, yellow.g, yellow.b, Model.MotionPhase == VisionMotionPhase.Charging ? 0.37f : 0.22f));
                Shade(new Rect(pocket.x, pocket.y, pocket.width, line), yellow);
                Shade(fire, new Color(green.r, green.g, green.b, 0.20f));
                Shade(new Rect(fire.x, fire.yMax - line, fire.width, line), green);
                DrawZoneLabel("Release zone", fire.x + 5f * scale, fire.y + 4f * scale, fire.width, scale, green);
                DrawZoneLabel("Charge zone", pocket.x + 4f * scale,
                    Mathf.Min(pocket.y + 4f * scale, image.yMax - 19f * scale), pocket.width, scale, yellow);
                DrawWrist(image, leftWrist, scale);
                DrawWrist(image, rightWrist, scale);
            }
            GUI.Label(new Rect(image.x, image.yMax + 5f * scale, image.width, 40f * scale),
                hasPoseGuide ? "Hold your hand low. Lift past the green line to shoot." :
                "Keep your shoulders and hands in view.", label);
        }

        private static void DrawZoneLabel(string text, float x, float y, float width, float scale, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = color }
            };
            var rect = new Rect(x, y, Mathf.Min(width, style.CalcSize(new GUIContent(text)).x + 4f * scale), 18f * scale);
            Shade(rect, new Color(0.03f, 0.05f, 0.07f, 0.82f));
            GUI.Label(rect, text, style);
        }

        private static void DrawWrist(Rect image, Vector2? marker, float scale)
        {
            if (!marker.HasValue) return;
            float size = 8f * scale;
            var point = marker.Value;
            var dot = new Rect(
                Mathf.Clamp(image.x + image.width * point.x - size * 0.5f, image.x, image.xMax - size),
                Mathf.Clamp(image.y + image.height * point.y - size * 0.5f, image.y, image.yMax - size),
                size, size);
            Shade(dot, Color.white);
            Shade(new Rect(dot.x + scale, dot.y + scale, size - 2f * scale, size - 2f * scale), Color.cyan);
        }

        private static void Shade(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void DrawCollapsedStrip(Rect safeGui, float scale)
        {
            // Compact 16x96 left-edge tracking indicator strip (cyan -> yellow -> green)
            Rect strip = StripBounds(safeGui, scale);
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
