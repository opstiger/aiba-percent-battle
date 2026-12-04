using System;
using AiBA.Runtime;
using AiBA.Bootstrap;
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
        public event Action CameraSettingsRequested;

        private Texture2D preview;
        private Color32[] replayCameraPixels;
        private double lastReplayCameraTime = double.NegativeInfinity;
        public Color32[] ReplayCameraPixels => Model.ShouldExportCameraPip ? replayCameraPixels : null;

        public void CaptureReplayPreview(byte[] rgba, int width, int height, double now)
        {
            if (!Model.ShouldExportCameraPip || driver == null || !driver.Session.AcceptsInput || driver.Session.Current.paused)
                return;
            if (now - lastReplayCameraTime < 0.16) return;
            lastReplayCameraTime = now;
            int w = ReplayRecordingBuffer.CameraWidth, h = ReplayRecordingBuffer.CameraHeight;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int offset = (y * height / h * width + x * width / w) * 4;
                    pixels[y * w + x] = new Color32(rgba[offset], rgba[offset + 1], rgba[offset + 2], 255);
                }
            replayCameraPixels = pixels;
        }
        private Vector2? firstHand, secondHand;
        private TrainingGymRackRushDriver driver;
        private double touchFallbackToastUntil = double.NegativeInfinity;
        private void Awake() => driver = FindFirstObjectByType<TrainingGymRackRushDriver>();

        public void SetPreview(Texture2D texture)
        {
            preview = texture;
            if (texture == null) ClearReplayPreview();
        }

        internal void ClearReplayPreview()
        {
            replayCameraPixels = null;
            lastReplayCameraTime = double.NegativeInfinity;
        }
        public void SetHands(Vector2? first, Vector2? second)
        {
            firstHand = first;
            secondHand = second;
        }

        private bool InModal => driver != null && (driver.IsInMenu || driver.IsResultVisible ||
            driver.Session.Current.paused);
        private bool ShowToggle => driver == null || driver.IsInMenu || !InModal;

        public VisionStateModel Model { get; } = new VisionStateModel();

        public void ApplyNativeSample(VisionTelemetrySample sample)
        {
            var prev = Model.State;
            Model.ApplySample(sample);
            if (!Model.ShouldExportCameraPip) ClearReplayPreview();
            if (sample.state == VisionSessionState.TouchFallback && prev != VisionSessionState.TouchFallback)
                touchFallbackToastUntil = Time.realtimeSinceStartupAsDouble + 2.6;
            else if (sample.state != VisionSessionState.TouchFallback)
                touchFallbackToastUntil = double.NegativeInfinity;
        }

        public void SwitchToTouchFallback()
        {
            TouchRequested?.Invoke();
            Model.TriggerTouchFallback("Switched to Touch · Hold screen to shoot");
            touchFallbackToastUntil = Time.realtimeSinceStartupAsDouble + 2.6;
        }

        public void SetCollapsed(bool collapsed)
        {
            Model.SetCollapsedPreference(collapsed);
            if (collapsed) ClearReplayPreview();
        }

        private Rect ToggleBounds(Rect safe, float scale) =>
            new Rect(safe.xMax - 168f * scale, safe.y + (driver != null && driver.IsInMenu ? 14f : 70f) * scale, 156f * scale, 48f * scale);

        private Rect MenuPermissionBannerBounds(Rect safe, float scale) =>
            new Rect(safe.x + 12f * scale, safe.y + 70f * scale, safe.width - 24f * scale, 114f * scale);

        private Rect CardBounds(Rect safe, float scale)
        {
            if (preview == null)
            {
                bool denied = Model.State == VisionSessionState.PermissionDenied;
                bool showSettings = denied && (CameraSettingsRequested != null || MotionRequested != null);
                float h = denied ? (showSettings ? 236f : 180f) : 196f;
                return new Rect(safe.x + 10f * scale, safe.y + 123f * scale, Mathf.Min(safe.width - 20f * scale, 252f * scale), h * scale);
            }
            float width = Mathf.Min(safe.width * 0.48f, 252f * scale);
            float imageHeight = (width - 16f * scale) * preview.height / preview.width;
            bool showPreviewFallback = Model.State == VisionSessionState.TrackingLost || Model.State == VisionSessionState.Calibrating;
            return new Rect(safe.x + 10f * scale, safe.y + 123f * scale, width, imageHeight + (showPreviewFallback ? 180f : 120f) * scale);
        }

        private Rect StripBounds(Rect safe, float scale) =>
            new Rect(safe.x, safe.y + 123f * scale, 48f * scale, 96f * scale);

        private Rect SafeBounds()
        {
            Rect safe = Screen.safeArea;
            return new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
        }

        public bool ContainsTouch(Vector2 screenPoint)
        {
            if (MotionRequested == null) return false;
            Rect safe = SafeBounds();
            float scale = PhoneMenu.Scale(safe);
            var point = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
            if (ShowToggle && ToggleBounds(safe, scale).Contains(point)) return true;
            if (driver != null && driver.IsInMenu && Model.State == VisionSessionState.PermissionDenied)
                return MenuPermissionBannerBounds(safe, scale).Contains(point);
            if (InModal || Model.State == VisionSessionState.Off || Model.State == VisionSessionState.TouchFallback) return false;
            return (Model.IsPanelCollapsed ? StripBounds(safe, scale) : CardBounds(safe, scale)).Contains(point);
        }

        private void OnGUI()
        {
            Rect safe = SafeBounds();
            float scale = PhoneMenu.Scale(safe);
            bool touchMode = Model.State == VisionSessionState.Off ||
                Model.State == VisionSessionState.TouchFallback ||
                Model.State == VisionSessionState.PermissionDenied;
            var btnStyle = PhoneMenu.ButtonStyle(scale);
            if (ShowToggle && MotionRequested != null &&
                PhoneMenu.Button(ToggleBounds(safe, scale), Model.State == VisionSessionState.PermissionDenied ? "Open Settings" : touchMode ? "Motion Camera" : "Use Touch", btnStyle))
            {
                if (Model.State == VisionSessionState.PermissionDenied) CameraSettingsRequested?.Invoke();
                else if (touchMode) MotionRequested.Invoke();
                else SwitchToTouchFallback();
            }

            if (driver != null && driver.IsInMenu && Model.State == VisionSessionState.PermissionDenied)
            {
                DrawMenuPermissionBanner(safe, scale, btnStyle);
                return;
            }

            if (InModal) return;
            if (Model.IsPanelCollapsed)
            {
                DrawCollapsedStrip(safe, scale);
                return;
            }

            if (Model.State == VisionSessionState.TouchFallback)
            {
                if (Time.realtimeSinceStartupAsDouble < touchFallbackToastUntil)
                    DrawTouchFallbackToast(safe, scale);
                return;
            }

            if (Model.State == VisionSessionState.Off) return;

            Rect card = CardBounds(safe, scale);
            PhoneMenu.Fill(card, PhoneMenu.Panel);
            PhoneMenu.Fill(new Rect(card.x, card.y, card.width, 3f * scale), PhaseColor(Model.MotionPhase, Model.State));

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = PhaseColor(Model.MotionPhase, Model.State) }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14.5f * scale),
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            string phaseLabel = Model.State switch
            {
                VisionSessionState.Initializing => "Starting camera…",
                VisionSessionState.PermissionDenied => "Camera access off",
                VisionSessionState.TrackingLost => "Tracking lost",
                VisionSessionState.Calibrating => "Finding hands…",
                _ => Model.MotionPhase switch
                {
                    VisionMotionPhase.Charging => "Charging",
                    VisionMotionPhase.Release => "Shot released",
                    _ => firstHand.HasValue && secondHand.HasValue ? "2/2 hands" : (firstHand.HasValue || secondHand.HasValue ? "1/2 hands" : "Show hands")
                }
            };
            bool canCollapse = Model.State == VisionSessionState.TrackingActive && !Model.IsForceExpanded;
            float titleW = canCollapse ? card.width - 58f * scale : card.width - 20f * scale;
            GUI.Label(new Rect(card.x + 10f * scale, card.y + 10 * scale, titleW, 30 * scale),
                phaseLabel, titleStyle);

            // Collapse button (allowed only when TrackingActive and not force-expanded)
            if (canCollapse)
            {
                if (PhoneMenu.Button(new Rect(card.xMax - 49 * scale, card.y + 4 * scale, 44 * scale, 42 * scale), "−", btnStyle))
                {
                    SetCollapsed(true);
                }
            }

            if (preview != null)
            {
                DrawCameraPreview(card, scale, bodyStyle, btnStyle);
                return;
            }

            GUI.Label(new Rect(card.x + 10 * scale, card.y + 44 * scale, card.width - 20 * scale, 64 * scale), Model.GuidanceBanner, bodyStyle);

            float btnY;
            if (Model.State == VisionSessionState.PermissionDenied)
            {
                btnY = card.y + 116 * scale;
                if (CameraSettingsRequested != null || MotionRequested != null)
                {
                    if (PhoneMenu.Button(new Rect(card.x + 10 * scale, btnY, card.width - 20 * scale, 48 * scale), "Open Settings", btnStyle, true))
                    {
                        if (CameraSettingsRequested != null) CameraSettingsRequested.Invoke();
                        else MotionRequested?.Invoke();
                    }
                    btnY += 56 * scale;
                }
            }
            else
            {
                // Progress / Tracking confidence meter for Initializing / Calibrating / TrackingLost
                float meterVal = Model.State == VisionSessionState.Calibrating
                    ? Model.CalibrationProgress01
                    : Model.TrackingConfidence01;
                Rect bar = new Rect(card.x + 10 * scale, card.y + 114 * scale, card.width - 20 * scale, 10 * scale);
                Color prev = GUI.color;
                GUI.Box(bar, GUIContent.none);
                GUI.color = PhaseColor(Model.MotionPhase, Model.State);
                GUI.DrawTexture(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * meterVal, bar.height - 4), Texture2D.whiteTexture);
                GUI.color = prev;
                btnY = card.y + 134 * scale;
            }

            // Touch fallback button on PermissionDenied / TrackingLost / Calibrating
            if (Model.State == VisionSessionState.PermissionDenied ||
                Model.State == VisionSessionState.TrackingLost ||
                Model.State == VisionSessionState.Calibrating)
            {
                if (PhoneMenu.Button(new Rect(card.x + 10 * scale, btnY, card.width - 20 * scale, 48 * scale), "Use Touch", btnStyle))
                {
                    SwitchToTouchFallback();
                }
            }
        }

        private void DrawMenuPermissionBanner(Rect safe, float scale, GUIStyle btnStyle)
        {
            Rect banner = MenuPermissionBannerBounds(safe, scale);
            PhoneMenu.Fill(banner, PhoneMenu.Panel);
            PhoneMenu.Fill(new Rect(banner.x, banner.y, banner.width, 3f * scale), PhaseColor(Model.MotionPhase, VisionSessionState.PermissionDenied));
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = PhaseColor(Model.MotionPhase, VisionSessionState.PermissionDenied) }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14 * scale),
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(banner.x + 12f * scale, banner.y + 10f * scale, banner.width - 24f * scale, 24f * scale),
                "Camera access off", titleStyle);
            GUI.Label(new Rect(banner.x + 12f * scale, banner.y + 34f * scale, banner.width - 24f * scale, 26f * scale),
                "Enable Camera in Settings to use motion, or play with Touch.", bodyStyle);
            float halfW = (banner.width - 32f * scale) * 0.5f;
            float by = banner.y + 62f * scale;
            if (PhoneMenu.Button(new Rect(banner.x + 12f * scale, by, halfW, 42f * scale), "Open Settings", btnStyle, true))
            {
                if (CameraSettingsRequested != null) CameraSettingsRequested.Invoke();
                else MotionRequested?.Invoke();
            }
            if (PhoneMenu.Button(new Rect(banner.x + 20f * scale + halfW, by, halfW, 42f * scale), "Use Touch", btnStyle))
            {
                SwitchToTouchFallback();
            }
        }

        private void DrawTouchFallbackToast(Rect safe, float scale)
        {
            Rect toast = new Rect(safe.x + 10f * scale, safe.y + 123f * scale, Mathf.Min(safe.width - 20f * scale, 276f * scale), 44f * scale);
            PhoneMenu.Fill(toast, PhoneMenu.Panel);
            PhoneMenu.Fill(new Rect(toast.x, toast.y, 4f * scale, toast.height), PhaseColor(VisionMotionPhase.Ready, VisionSessionState.TouchFallback));
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(toast.x + 12f * scale, toast.y, toast.width - 18f * scale, toast.height),
                "Touch active · Hold screen to shoot", style);
        }

        private void DrawCameraPreview(Rect card, float scale, GUIStyle label, GUIStyle btnStyle)
        {
            bool showFallback = Model.State == VisionSessionState.TrackingLost || Model.State == VisionSessionState.Calibrating;
            float footerH = showFallback ? 180f : 120f;
            var image = new Rect(card.x + 8f * scale, card.y + 50f * scale,
                card.width - 16f * scale, card.height - footerH * scale);
            GUI.DrawTexture(image, preview, ScaleMode.StretchToFill);
            if (Model.State == VisionSessionState.TrackingLost)
            {
                Shade(image, new Color(0.95f, 0.24f, 0.20f, 0.24f));
            }
            var chargeZone = HandShotZones.Charge;
            var pocket = new Rect(image.x + image.width * chargeZone.x, image.y + image.height * chargeZone.y,
                image.width * chargeZone.width, image.height * chargeZone.height);
            var fire = new Rect(image.x, image.y, image.width, image.height * HandShotZones.ReleaseY);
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
            DrawWrist(image, firstHand, scale);
            DrawWrist(image, secondHand, scale);
            string hint = Model.State == VisionSessionState.TrackingLost
                ? "Uncover camera, show hands, or use Touch."
                : (Model.MotionPhase == VisionMotionPhase.Charging
                    ? "Lift either hand into green."
                    : "Hold both hands in yellow.");
            GUI.Label(new Rect(image.x, image.yMax + 6f * scale, image.width, 60f * scale), hint, label);
            if (showFallback)
            {
                if (PhoneMenu.Button(new Rect(image.x, image.yMax + 70f * scale, image.width, 48f * scale), "Use Touch", btnStyle))
                {
                    SwitchToTouchFallback();
                }
            }
        }

        private static void DrawZoneLabel(string text, float x, float y, float width, float scale, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = color }
            };
            var rect = new Rect(x, y, Mathf.Min(width, style.CalcSize(new GUIContent(text)).x + 4f * scale), 22f * scale);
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
            Rect hitArea = StripBounds(safeGui, scale);
            Rect strip = new Rect(hitArea.x + 6f * scale, hitArea.y, 16f * scale, hitArea.height);
            GUI.Box(strip, GUIContent.none);

            float fillH = (strip.height - 4f) * Mathf.Clamp01(Model.TrackingConfidence01);
            Color prev = GUI.color;
            GUI.color = PhaseColor(Model.MotionPhase, Model.State);
            GUI.DrawTexture(new Rect(strip.x + 2f, strip.yMax - 2f - fillH, strip.width - 4f, fillH), Texture2D.whiteTexture);
            GUI.color = prev;

            if (GUI.Button(hitArea, GUIContent.none, GUIStyle.none))
            {
                SetCollapsed(false);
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
