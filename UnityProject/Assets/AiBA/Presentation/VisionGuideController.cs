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
            if (!Model.ShouldExportCameraPip || driver == null || !driver.CanCaptureReplayCamera)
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

        private bool InModal => driver != null && (driver.IsInMenu || driver.IsResultVisible || driver.IsGameplayPaused);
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
            // 1:1 Web #visionPreview mobile dock: left:10px, bottom:122px, width:142-176px (styles.css:526)
            float width = Mathf.Clamp(safe.width * 0.38f, 142f * scale, 188f * scale);
            float h;
            if (preview == null)
            {
                bool denied = Model.State == VisionSessionState.PermissionDenied;
                bool showSettings = denied && (CameraSettingsRequested != null || MotionRequested != null);
                h = denied ? (showSettings ? 210f * scale : 168f * scale) : 176f * scale;
            }
            else
            {
                float imageHeight = (width - 12f * scale) * preview.height / Mathf.Max(1, preview.width);
                bool showPreviewFallback = Model.State == VisionSessionState.TrackingLost || Model.State == VisionSessionState.Calibrating;
                h = imageHeight + (showPreviewFallback ? 156f : 104f) * scale;
            }
            float y = Mathf.Max(safe.y + 84f * scale, safe.yMax - 122f * scale - h);
            return new Rect(safe.x + 10f * scale, y, width, h);
        }

        private Rect StripBounds(Rect safe, float scale) =>
            new Rect(safe.x + 6f * scale, Mathf.Max(safe.y + 110f * scale, safe.center.y - 48f * scale), 28f * scale, 96f * scale);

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
            // Keep cover menu & touch gameplay clutter-free like Web (no floating "Motion Camera" pill over shooter/menu)
            if (ShowToggle && MotionRequested != null && !touchMode &&
                PhoneMenu.Button(ToggleBounds(safe, scale), "Use Touch", btnStyle))
            {
                SwitchToTouchFallback();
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
            Color accent = PhaseColor(Model.MotionPhase, Model.State);
            // 1:1 Web #visionPreview shell: #050912 fill, 2px solid accent border, 5px hard drop shadow (styles.css:146-147)
            Shade(new Rect(card.x + 5f * scale, card.y + 5f * scale, card.width, card.height), new Color(0f, 0f, 0f, 0.72f));
            Shade(card, accent);
            float bw = Mathf.Max(2f, 2f * scale);
            Shade(new Rect(card.x + bw, card.y + bw, card.width - bw * 2f, card.height - bw * 2f), new Color(0.020f, 0.035f, 0.071f, 0.96f));

            // 1:1 .visionHead header bar (#0a111d, 25px height): "● LOCAL POSE" + ⌄ fold + × close (index.html:78)
            float headH = 26f * scale;
            Rect headRect = new Rect(card.x + bw, card.y + bw, card.width - bw * 2f, headH);
            Shade(headRect, new Color(0.039f, 0.067f, 0.114f, 1f));
            Shade(new Rect(headRect.x, headRect.yMax, headRect.width, 1f), new Color(1f, 1f, 1f, 0.14f));

            var headDotStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = accent }
            };
            var headTxtStyle = new GUIStyle(headDotStyle)
            {
                normal = { textColor = new Color(0.663f, 0.773f, 0.839f, 1f) } // #a9c5d6
            };
            GUI.Label(new Rect(headRect.x + 6f * scale, headRect.y, 12f * scale, headH), "●", headDotStyle);
            GUI.Label(new Rect(headRect.x + 16f * scale, headRect.y, headRect.width - 68f * scale, headH), "LOCAL POSE", headTxtStyle);

            float headBtnW = 24f * scale;
            bool canCollapse = Model.State == VisionSessionState.TrackingActive && !Model.IsForceExpanded;
            Rect closeRect = new Rect(headRect.xMax - headBtnW, headRect.y, headBtnW, headH);
            Shade(closeRect, new Color(0.067f, 0.098f, 0.145f, 1f));
            GUI.Label(closeRect, "×", new GUIStyle(headTxtStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(14f * scale) });
            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
                SwitchToTouchFallback();

            if (canCollapse)
            {
                Rect foldRect = new Rect(closeRect.x - headBtnW - 1f, headRect.y, headBtnW, headH);
                Shade(foldRect, new Color(0.067f, 0.098f, 0.145f, 1f));
                GUI.Label(foldRect, "⌄", new GUIStyle(headTxtStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13f * scale) });
                if (GUI.Button(foldRect, GUIContent.none, GUIStyle.none))
                    SetCollapsed(true);
            }

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12.5f * scale),
                fontStyle = FontStyle.Bold,
                normal = { textColor = accent }
            };
            var bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11f * scale),
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            string phaseLabel = Model.State switch
            {
                VisionSessionState.Initializing => "等待启动…",
                VisionSessionState.PermissionDenied => "摄像头权限未开",
                VisionSessionState.TrackingLost => "目标脱离画面",
                VisionSessionState.Calibrating => "举手校准中…",
                _ => Model.MotionPhase switch
                {
                    VisionMotionPhase.Charging => "蓄力中 · 保持动作",
                    VisionMotionPhase.Release => "已出手!",
                    _ => firstHand.HasValue && secondHand.HasValue ? "双手已就位 (2/2)" : (firstHand.HasValue || secondHand.HasValue ? "单手就位 (1/2)" : "请举起双手")
                }
            };
            GUI.Label(new Rect(card.x + 8f * scale, headRect.yMax + 4f * scale, card.width - 16f * scale, 20f * scale),
                phaseLabel, titleStyle);

            if (preview != null)
            {
                DrawCameraPreview(card, scale, bodyStyle, btnStyle);
                return;
            }

            float bodyY = headRect.yMax + 28f * scale;
            GUI.Label(new Rect(card.x + 8f * scale, bodyY, card.width - 16f * scale, 52f * scale), Model.GuidanceBanner, bodyStyle);

            float btnY;
            if (Model.State == VisionSessionState.PermissionDenied)
            {
                btnY = bodyY + 56f * scale;
                if (CameraSettingsRequested != null || MotionRequested != null)
                {
                    if (PhoneMenu.Button(new Rect(card.x + 10 * scale, btnY, card.width - 20 * scale, 42 * scale), "打开设置", btnStyle, true))
                    {
                        if (CameraSettingsRequested != null) CameraSettingsRequested.Invoke();
                        else MotionRequested?.Invoke();
                    }
                    btnY += 48f * scale;
                }
            }
            else
            {
                // Progress / Tracking confidence meter for Initializing / Calibrating / TrackingLost
                float meterVal = Model.State == VisionSessionState.Calibrating
                    ? Model.CalibrationProgress01
                    : Model.TrackingConfidence01;
                Rect bar = new Rect(card.x + 8 * scale, bodyY + 54f * scale, card.width - 16 * scale, 9 * scale);
                Color prev = GUI.color;
                GUI.Box(bar, GUIContent.none);
                GUI.color = PhaseColor(Model.MotionPhase, Model.State);
                GUI.DrawTexture(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * meterVal, bar.height - 4), Texture2D.whiteTexture);
                GUI.color = prev;
                btnY = bodyY + 72f * scale;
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
                "已切回触屏 · 按住屏幕蓄力出手", style);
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
            // 1:1 Web #visionStrip: compact vertical left-edge tab with status dot + stacked POSE text
            Rect hitArea = StripBounds(safeGui, scale);
            Color accent = PhaseColor(Model.MotionPhase, Model.State);
            Shade(new Rect(hitArea.x + 2f * scale, hitArea.y + 2f * scale, hitArea.width, hitArea.height), new Color(0f, 0f, 0f, 0.7f));
            Shade(hitArea, accent);
            Shade(new Rect(hitArea.x + 2f, hitArea.y + 2f, hitArea.width - 4f, hitArea.height - 4f), new Color(0.024f, 0.043f, 0.082f, 0.94f));

            float dotSz = 7f * scale;
            Shade(new Rect(hitArea.center.x - dotSz * 0.5f, hitArea.y + 10f * scale, dotSz, dotSz), accent);

            var poseStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(9.5f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.84f, 0.93f, 1f, 1f) }
            };
            GUI.Label(new Rect(hitArea.x, hitArea.y + 22f * scale, hitArea.width, 66f * scale), "P\nO\nS\nE", poseStyle);

            if (GUI.Button(hitArea, GUIContent.none, GUIStyle.none))
                SetCollapsed(false);
        }

        private static Color PhaseColor(VisionMotionPhase phase, VisionSessionState state)
        {
            // 1:1 Web styles.css:145-152 phase accents (#70e8ff align, #ffd23f hold/armed, #7CFC6B charging, #fff release, #ff5d4d error)
            if (state == VisionSessionState.PermissionDenied || state == VisionSessionState.TrackingLost)
                return new Color(1f, 0.365f, 0.302f, 1f); // #ff5d4d
            if (state == VisionSessionState.TouchFallback)
                return new Color(0.68f, 0.78f, 0.96f, 1f);
            return phase switch
            {
                VisionMotionPhase.Charging => new Color(0.486f, 0.988f, 0.420f, 1f), // #7CFC6B
                VisionMotionPhase.Release => Color.white,                             // #ffffff
                VisionMotionPhase.Ready => new Color(1f, 0.824f, 0.247f, 1f),       // #ffd23f
                _ => new Color(0.439f, 0.910f, 1f, 1f)                              // #70e8ff
            };
        }
    }
}
