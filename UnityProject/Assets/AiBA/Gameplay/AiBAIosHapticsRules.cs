// TT-11 haptics rules: Web haptics.js (frozen v2.49.16) ported to the iOS Taptic
// Engine vocabulary. Pure rules, no engine types (AiBA.Gameplay has
// noEngineReferences, so this file cannot reference AiBA.Runtime either).
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Web source (ios-version/src/haptics.js): navigator.vibrate patterns only.
// iOS Safari has no vibrate, so Web haptics only ever fired on Android Chrome.
// The iOS rendering below uses the five native sensations the bridge can
// actually produce; every pattern is a sequence of those sensations with
// Web-derived gaps.
//
//   Web pattern                     iOS rendering (this file)
//   rim 16ms                        Heavy once (throttle 120ms, Web playerRimHaptic)
//   impact 6..28ms by impulse      Heavy once (throttle 90ms, Web impactHaptic);
//                                   the 6..28ms gradation is recorded by the
//                                   engine (LastImpactMilliseconds) but NOT
//                                   rendered: Taptic has no duration control,
//                                   and the bridge has no Medium cue (see §4)
//   clutchMake [70,50,110]          Heavy, 50ms gap, Error
//   heroShot [25,40,70]             Light, 40ms gap, Rigid (rising)
//   victory [50,60,50,60,150]       Success x3, 60ms gaps
//   exhausted [40,30,50]            no Unity trigger (no stamina system)
//
// Brief tiers with no Web equivalent (engine-defined shapes, gaps noted):
//   sweet-zone entry -> Light single, once per charge
//   release snap     -> Rigid single ("清脆脉冲": Rigid is the sharpest impact style)
//   swish            -> Success x2, 90ms gap ("空心刷网双击")
//   streak flame 3/5/8 -> Rigid, 90ms gap, Success (replaces plain swish on milestone makes)
//   level end        -> Success single (preserves TrainingGymAudioHaptics' old end tick)
//   run lost (battle) -> Error single

using System;

namespace AiBA.Gameplay
{
    /// <summary>Native Taptic sensations the bridge can produce (see IosHapticsBridge).</summary>
    public enum HapticPulse
    {
        Light,   // UIImpactFeedbackStyleLight  (bridge SweetSpotTick)
        Rigid,   // UIImpactFeedbackStyleRigid  (bridge ReleaseSnap, iOS 13+)
        Heavy,   // UIImpactFeedbackStyleHeavy  (bridge RimClang)
        Success, // UINotificationFeedbackTypeSuccess (bridge SwishSuccess)
        Error    // UINotificationFeedbackTypeError   (bridge BuzzerRumble)
    }

    /// <summary>One haptic pattern: pulses fired in order, GapMilliseconds between pulses.</summary>
    public struct HapticPattern
    {
        public readonly HapticPulse[] Pulses;
        public readonly int GapMilliseconds;

        public HapticPattern(HapticPulse[] pulses, int gapMilliseconds)
        {
            Pulses = pulses;
            GapMilliseconds = gapMilliseconds;
        }

        public int PulseCount => Pulses == null ? 0 : Pulses.Length;
    }

    public static class AiBAIosHapticsRules
    {
        // ---- Web haptics.js throttles (milliseconds) ----
        public const int RimThrottleMilliseconds = 120;   // playerRimHaptic: 120ms global window
        public const int ImpactThrottleMilliseconds = 90; // impactHaptic: 90ms global window

        // ---- Pattern gaps (milliseconds; Web pattern gaps where Web has them) ----
        public const int SwishGapMilliseconds = 90;   // engine-defined; Web impact floor
        public const int StreakGapMilliseconds = 90;  // engine-defined; matches swish double-tap
        public const int ClutchGapMilliseconds = 50;  // clutchMake [70,50,110]
        public const int VictoryGapMilliseconds = 60; // victory [50,60,50,60,150]
        public const int HeroGapMilliseconds = 40;    // heroShot [25,40,70]

        // ---- Streak-flame milestones (TT-12 dialogue table: 3 / 5 / 8) ----
        public static readonly int[] StreakFlameThresholds = { 3, 5, 8 };

        // ---- Web impactHaptic: ms = clamp(round(6 + impulse * 3.2), 6, 28) ----
        public static int ImpactMilliseconds(double impulse)
        {
            if (!double.IsFinite(impulse)) impulse = 0;
            int ms = (int)Math.Round(6.0 + impulse * 3.2);
            if (ms < 6) ms = 6;
            if (ms > 28) ms = 28;
            return ms;
        }

        // ---- Web swish test: |power - ideal| <= zone * 0.5 (power/ideal/zone all 0..100) ----
        public static bool IsInSweetZone(double power, double idealPower, double sweetZone)
        {
            if (!double.IsFinite(power) || !double.IsFinite(idealPower) || !double.IsFinite(sweetZone)) return false;
            return Math.Abs(power - idealPower) <= sweetZone * 0.5;
        }

        // ---- Web hapticClutchNow, battle half: either side >= 85 ----
        public static bool IsClutchByScore(int playerScore, int opponentScore)
        {
            return Math.Max(playerScore, opponentScore) >= 85;
        }

        // ---- Web hapticClutchNow, timer half: running, <= 10s left (ticks at 60/s) ----
        public static bool IsClutchByTimer(int remainingTicks)
        {
            return remainingTicks > 0 && remainingTicks <= 10 * ClassicRackRush.TicksPerSecond;
        }

        public static bool IsStreakFlame(int streak)
        {
            for (int i = 0; i < StreakFlameThresholds.Length; i++)
                if (streak == StreakFlameThresholds[i]) return true;
            return false;
        }

        // ---- Patterns (Web-derived gaps; engine-defined shapes marked in the header) ----
        public static HapticPattern SweetZonePattern() =>
            new HapticPattern(new[] { HapticPulse.Light }, 0);

        public static HapticPattern ReleasePattern() =>
            new HapticPattern(new[] { HapticPulse.Rigid }, 0);

        public static HapticPattern SwishPattern() =>
            new HapticPattern(new[] { HapticPulse.Success, HapticPulse.Success }, SwishGapMilliseconds);

        public static HapticPattern RimPattern() =>
            new HapticPattern(new[] { HapticPulse.Heavy }, 0);

        public static HapticPattern StreakFlamePattern() =>
            new HapticPattern(new[] { HapticPulse.Rigid, HapticPulse.Success }, StreakGapMilliseconds);

        public static HapticPattern ClutchMakePattern() =>
            new HapticPattern(new[] { HapticPulse.Heavy, HapticPulse.Error }, ClutchGapMilliseconds);

        public static HapticPattern VictoryPattern() =>
            new HapticPattern(new[] { HapticPulse.Success, HapticPulse.Success, HapticPulse.Success }, VictoryGapMilliseconds);

        public static HapticPattern LevelEndPattern() =>
            new HapticPattern(new[] { HapticPulse.Success }, 0);

        public static HapticPattern RunLostPattern() =>
            new HapticPattern(new[] { HapticPulse.Error }, 0);

        public static HapticPattern HeroShotPattern() =>
            new HapticPattern(new[] { HapticPulse.Light, HapticPulse.Rigid }, HeroGapMilliseconds);
    }
}
