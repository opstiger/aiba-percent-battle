using System;
using UnityEngine;

namespace AiBA.Runtime
{
    // Normalized, mirrored camera coordinates with the origin at the top left.
    public static class HandShotZones
    {
        public static readonly Rect Charge = Rect.MinMaxRect(0.06f, 0.65f, 0.94f, 1f);
        public const float ReleaseY = 0.32f;

        public static bool InCharge(Vector2? hand) => hand is Vector2 p &&
            p.x >= Charge.xMin && p.x <= Charge.xMax && p.y >= Charge.yMin && p.y <= Charge.yMax;
        public static bool InRelease(Vector2? hand) => hand is Vector2 p && p.y <= ReleaseY;
    }

    public enum VisionSessionState
    {
        Off = 0,
        PermissionDenied = 1,
        Initializing = 2,
        Calibrating = 3,
        TrackingActive = 4,
        TrackingLost = 5,
        TouchFallback = 6
    }

    public enum VisionMotionPhase
    {
        Ready = 0,     // Cyan
        Charging = 1,  // Yellow
        Release = 2    // Green
    }

    [Serializable]
    public struct VisionTelemetrySample
    {
        public VisionSessionState state;
        public VisionMotionPhase motionPhase;
        public float trackingConfidence01;
        public float calibrationProgress01;
        public double timestampSeconds;
        /// <summary>Optional 12 normalized [0..1] 2D upper-body/arm skeleton points (x,y).</summary>
        public Vector2[] skeletonPoints;
    }

    /// <summary>
    /// Shared runtime state model for UNI-04 (UI) and NAT-01 (native iOS camera/pose bridge).
    /// Enforces privacy collapse rules (collapsed strip hides PIP face feed from exports while
    /// preserving skeleton overlay) and mandatory auto-expand triggers.
    /// </summary>
    public sealed class VisionStateModel
    {
        public VisionSessionState State { get; private set; } = VisionSessionState.Off;
        public VisionMotionPhase MotionPhase { get; private set; } = VisionMotionPhase.Ready;
        public float TrackingConfidence01 { get; private set; }
        public float CalibrationProgress01 { get; private set; }
        public bool OnboardingActive { get; set; }
        public bool UserPrefersCollapsedStrip { get; private set; }
        public Vector2[] LatestSkeleton { get; private set; } = Array.Empty<Vector2>();
        public string GuidanceBanner { get; private set; } = "Touch Mode Active";

        /// <summary>
        /// Per DEVELOPMENT.zh-CN.md: 5 states force-expand the vision panel so tracking issues
        /// or onboarding are never hidden silently behind the 16x96 side strip.
        /// </summary>
        public bool IsForceExpanded =>
            OnboardingActive ||
            State == VisionSessionState.PermissionDenied ||
            State == VisionSessionState.Initializing ||
            State == VisionSessionState.Calibrating ||
            State == VisionSessionState.TrackingLost;

        public bool IsPanelCollapsed =>
            State == VisionSessionState.TrackingActive && UserPrefersCollapsedStrip && !IsForceExpanded;

        /// <summary>
        /// Privacy rule: when collapsed to side strip or not actively tracking, live face PIP
        /// MUST NOT be composited into exported recordings; skeleton overlay remains allowed.
        /// </summary>
        public bool ShouldExportCameraPip => State == VisionSessionState.TrackingActive && !IsPanelCollapsed;
        public bool ShouldExportSkeleton => LatestSkeleton != null && LatestSkeleton.Length > 0;

        public void SetCollapsedPreference(bool collapsed)
        {
            UserPrefersCollapsedStrip = collapsed;
        }

        public void ApplySample(VisionTelemetrySample sample)
        {
            State = sample.state;
            MotionPhase = sample.motionPhase;
            TrackingConfidence01 = Mathf.Clamp01(sample.trackingConfidence01);
            CalibrationProgress01 = Mathf.Clamp01(sample.calibrationProgress01);
            if (sample.skeletonPoints != null)
            {
                LatestSkeleton = sample.skeletonPoints;
            }

            GuidanceBanner = State switch
            {
                VisionSessionState.PermissionDenied => "Enable Camera in Settings, then return here, or switch to Touch.",
                VisionSessionState.Initializing => "Starting front camera… Hold still for a moment.",
                VisionSessionState.Calibrating => $"Stand in view · Calibrating {CalibrationProgress01 * 100f:F0}%",
                VisionSessionState.TrackingActive => $"Motion tracking active · {MotionPhase}",
                VisionSessionState.TrackingLost => "Camera blocked or hands out of view. Uncover lens or use Touch.",
                VisionSessionState.TouchFallback => "Switched to Touch · Hold screen to shoot",
                _ => "Touch Mode Active"
            };
        }

        public void TriggerTouchFallback(string reason = "Switched to Touch · Hold screen to shoot")
        {
            State = VisionSessionState.TouchFallback;
            TrackingConfidence01 = 0f;
            GuidanceBanner = reason;
        }
    }
}
