using System.Runtime.InteropServices;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum HapticCueKind
    {
        SweetSpotTick = 0,
        ReleaseSnap = 1,
        SwishSuccess = 2,
        RimClang = 3,
        BuzzerRumble = 4,
        HeroCelebration = 5
    }

    /// <summary>
    /// Native iOS tactile feedback bridge (SYS-07) backed by Plugins/iOS/AibaHaptics.mm
    /// (UIImpactFeedbackGenerator + UINotificationFeedbackGenerator), with safe no-op in Editor/batchmode.
    /// </summary>
    public static class IosHapticsBridge
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void AibaHaptics_Impact(int style);
        [DllImport("__Internal")] private static extern void AibaHaptics_Notify(int kind);
#endif
        public static bool Enabled { get; set; } = true;
        public static HapticCueKind LastCue { get; private set; }
        public static int TriggerCount { get; private set; }

        public static void Trigger(HapticCueKind cue)
        {
            if (!Enabled) return;
#if UNITY_EDITOR
            LastCue = cue;
            TriggerCount++;
            if (Application.isBatchMode) return;
#else
            if (Application.isBatchMode) return;
            LastCue = cue;
            TriggerCount++;
#endif

#if UNITY_IOS && !UNITY_EDITOR
            switch (cue)
            {
                case HapticCueKind.SweetSpotTick: AibaHaptics_Impact(0); break;
                case HapticCueKind.ReleaseSnap: AibaHaptics_Impact(4); break;
                case HapticCueKind.SwishSuccess: AibaHaptics_Notify(0); break;
                case HapticCueKind.RimClang: AibaHaptics_Impact(2); break;
                case HapticCueKind.BuzzerRumble: AibaHaptics_Notify(2); break;
                case HapticCueKind.HeroCelebration: AibaHaptics_Notify(0); break;
            }
#endif
        }
    }
}
