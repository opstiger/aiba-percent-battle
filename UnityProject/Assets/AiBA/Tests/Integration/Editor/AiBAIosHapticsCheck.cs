// TT-11 EditMode check: AiBAIosHapticsEngine + AiBAIosHapticsRules (Web haptics.js).
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Headless editor check; no scene or device is required. Follows the repo's
// existing check convention (static Run() + Require, same as ClassicRackRushCheck
// / AiBAVenueAudioEngineV3Check): this project has no NUnit tests, so these
// checks are plain static entry points run from the editor, not [Test] methods.
//
// The engine is driven with its test seams (TestNowSeconds + nullable
// overrides) so tests never touch the real mute pref and never need a live
// session or the Update loop: PlayDueSteps is called explicitly with the
// test clock. The engine must NOT subscribe in EditMode (OnEnable only
// re-subscribes while playing) -- VerifyEngineGates asserts IsTakeOverActive
// stays false after AddComponent.
//
// Bridge assertions use IosHapticsBridge.TriggerCount deltas (cumulative) and
// LastCue; in the Editor the bridge records both without firing native code.

using System;
using System.Reflection;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class AiBAIosHapticsCheck
    {
        public static void Run()
        {
            VerifyRuleConstants();
            VerifyImpactMilliseconds();
            VerifySweetZoneMath();
            VerifyClutchPredicates();
            VerifyPatterns();
            VerifyEngineGates();
            VerifyThrottle();
            VerifyShotPriority();
            VerifySweetZoneEdge();
            VerifyMultiPulseScheduling();
            VerifyPauseDropsQueue();
            Debug.Log("[AiBA][TT-11] PASS AiBAIosHapticsEngine: rules, patterns, mute/pause/menu gates, throttles, shot priority, sweet-zone edge, multi-pulse scheduling, pause drop");
        }

        // ---- Rules: constants ----

        private static void VerifyRuleConstants()
        {
            Require(AiBAIosHapticsRules.RimThrottleMilliseconds == 120, "rim throttle is 120ms (haptics.js playerRimHaptic)");
            Require(AiBAIosHapticsRules.ImpactThrottleMilliseconds == 90, "impact throttle is 90ms (haptics.js impactHaptic)");
            Require(AiBAIosHapticsRules.SwishGapMilliseconds == 90, "swish double-tap gap is 90ms");
            Require(AiBAIosHapticsRules.ClutchGapMilliseconds == 50, "clutch gap is 50ms (clutchMake [70,50,110])");
            Require(AiBAIosHapticsRules.VictoryGapMilliseconds == 60, "victory gap is 60ms (victory [50,60,50,60,150])");
            Require(AiBAIosHapticsRules.HeroGapMilliseconds == 40, "hero gap is 40ms (heroShot [25,40,70])");
            int[] thresholds = AiBAIosHapticsRules.StreakFlameThresholds;
            Require(thresholds.Length == 3 && thresholds[0] == 3 && thresholds[1] == 5 && thresholds[2] == 8,
                "streak-flame thresholds are 3/5/8 (TT-12 dialogue table)");
        }

        // ---- Rules: Web impactHaptic ms = clamp(round(6 + impulse * 3.2), 6, 28) ----

        private static void VerifyImpactMilliseconds()
        {
            Require(AiBAIosHapticsRules.ImpactMilliseconds(0) == 6, "impulse 0 -> 6ms (floor)");
            Require(AiBAIosHapticsRules.ImpactMilliseconds(1.0) == 9, "impulse 1.0 -> 9ms (6+3.2=9.2)");
            Require(AiBAIosHapticsRules.ImpactMilliseconds(6.875) == 28, "impulse 6.875 -> 28ms (6+22)");
            Require(AiBAIosHapticsRules.ImpactMilliseconds(10.0) == 28, "impulse 10 -> 28ms (ceiling)");
            Require(AiBAIosHapticsRules.ImpactMilliseconds(-5.0) == 6, "impulse -5 -> 6ms (floor)");
            Require(AiBAIosHapticsRules.ImpactMilliseconds(double.NaN) == 6, "impulse NaN -> 6ms");
        }

        // ---- Rules: Web swish test |power - ideal| <= zone * 0.5 ----

        private static void VerifySweetZoneMath()
        {
            Require(AiBAIosHapticsRules.IsInSweetZone(74, 74, 12), "exact ideal is in the zone");
            Require(AiBAIosHapticsRules.IsInSweetZone(80, 74, 12), "edge |err| == zone*0.5 is in the zone");
            Require(!AiBAIosHapticsRules.IsInSweetZone(80.01, 74, 12), "just outside the edge is out");
            Require(!AiBAIosHapticsRules.IsInSweetZone(60, 74, 12), "far outside is out");
            Require(!AiBAIosHapticsRules.IsInSweetZone(double.NaN, 74, 12), "NaN power is out");
        }

        // ---- Rules: Web hapticClutchNow halves ----

        private static void VerifyClutchPredicates()
        {
            Require(AiBAIosHapticsRules.IsClutchByScore(85, 0), "battle 85-0 is clutch");
            Require(AiBAIosHapticsRules.IsClutchByScore(0, 90), "battle 0-90 is clutch (either side)");
            Require(!AiBAIosHapticsRules.IsClutchByScore(84, 84), "battle 84-84 is not clutch");
            Require(AiBAIosHapticsRules.IsClutchByTimer(600), "600 ticks (10s) is clutch");
            Require(!AiBAIosHapticsRules.IsClutchByTimer(601), "601 ticks is not clutch");
            Require(!AiBAIosHapticsRules.IsClutchByTimer(0), "0 ticks left is not clutch");
            Require(AiBAIosHapticsRules.IsStreakFlame(3) && AiBAIosHapticsRules.IsStreakFlame(5) && AiBAIosHapticsRules.IsStreakFlame(8),
                "streaks 3/5/8 are flames");
            Require(!AiBAIosHapticsRules.IsStreakFlame(2) && !AiBAIosHapticsRules.IsStreakFlame(4) && !AiBAIosHapticsRules.IsStreakFlame(9),
                "streaks 2/4/9 are not flames");
        }

        // ---- Rules: pattern tables ----

        private static void VerifyPatterns()
        {
            RequirePattern(AiBAIosHapticsRules.SweetZonePattern(), new[] { HapticPulse.Light }, 0, "sweet-zone");
            RequirePattern(AiBAIosHapticsRules.ReleasePattern(), new[] { HapticPulse.Rigid }, 0, "release");
            RequirePattern(AiBAIosHapticsRules.SwishPattern(), new[] { HapticPulse.Success, HapticPulse.Success }, 90, "swish double-tap");
            RequirePattern(AiBAIosHapticsRules.RimPattern(), new[] { HapticPulse.Heavy }, 0, "rim");
            RequirePattern(AiBAIosHapticsRules.StreakFlamePattern(), new[] { HapticPulse.Rigid, HapticPulse.Success }, 90, "streak flame");
            RequirePattern(AiBAIosHapticsRules.ClutchMakePattern(), new[] { HapticPulse.Heavy, HapticPulse.Error }, 50, "clutch make");
            RequirePattern(AiBAIosHapticsRules.VictoryPattern(), new[] { HapticPulse.Success, HapticPulse.Success, HapticPulse.Success }, 60, "victory");
            RequirePattern(AiBAIosHapticsRules.LevelEndPattern(), new[] { HapticPulse.Success }, 0, "level end");
            RequirePattern(AiBAIosHapticsRules.RunLostPattern(), new[] { HapticPulse.Error }, 0, "run lost");
            RequirePattern(AiBAIosHapticsRules.HeroShotPattern(), new[] { HapticPulse.Light, HapticPulse.Rigid }, 40, "hero shot");
        }

        private static void RequirePattern(HapticPattern pattern, HapticPulse[] expected, int gap, string name)
        {
            Require(pattern.PulseCount == expected.Length, name + " pulse count");
            Require(pattern.GapMilliseconds == gap, name + " gap");
            for (int i = 0; i < expected.Length; i++)
                Require(pattern.Pulses[i] == expected[i], name + " pulse " + i);
        }

        // ---- Engine: mute / pause / menu / bridge gates ----

        private static void VerifyEngineGates()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                Require(!AiBAIosHapticsEngine.IsTakeOverActive, "engine does not take over in EditMode (no Start/Update)");
                engine.TestNowSeconds = 100f;
                engine.MutedOverride = false;

                int before = IosHapticsBridge.TriggerCount;
                Require(engine.OnRelease(), "release fires when unmuted (batchmode override)");
                Require(engine.LastTier == "release", "last tier is release");
                Require(string.IsNullOrEmpty(engine.LastBlockedReason), "no block reason on success");
                Require(IosHapticsBridge.TriggerCount == before + 1, "bridge recorded one release cue");
                Require(IosHapticsBridge.LastCue == HapticCueKind.ReleaseSnap, "release maps to ReleaseSnap (Rigid)");

                engine.MutedOverride = true;
                before = IosHapticsBridge.TriggerCount;
                Require(!engine.OnRelease(), "muted blocks release");
                Require(engine.LastBlockedReason == "muted", "block reason is muted");
                Require(IosHapticsBridge.TriggerCount == before, "muted fires nothing");
                engine.MutedOverride = false;

                engine.PausedOverride = true;
                before = IosHapticsBridge.TriggerCount;
                Require(!engine.OnRelease(), "paused blocks release");
                Require(engine.LastBlockedReason == "paused", "block reason is paused");
                Require(IosHapticsBridge.TriggerCount == before, "paused fires nothing");
                engine.PausedOverride = false;

                engine.InMenuOverride = true;
                before = IosHapticsBridge.TriggerCount;
                Require(!engine.OnRelease(), "menu blocks release");
                Require(engine.LastBlockedReason == "in-menu", "block reason is in-menu");
                Require(IosHapticsBridge.TriggerCount == before, "menu fires nothing");
                engine.InMenuOverride = false;

                IosHapticsBridge.Enabled = false;
                try
                {
                    before = IosHapticsBridge.TriggerCount;
                    Require(!engine.OnRelease(), "disabled bridge blocks release");
                    Require(engine.LastBlockedReason == "bridge-disabled", "block reason is bridge-disabled");
                    Require(IosHapticsBridge.TriggerCount == before, "disabled bridge fires nothing");
                }
                finally
                {
                    IosHapticsBridge.Enabled = true;
                }

                Require(engine.OnRelease(), "release fires again after overrides cleared");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---- Engine: rim / impact throttles (Web 120ms / 90ms) ----

        private static void VerifyThrottle()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                engine.TestNowSeconds = 200f;
                engine.MutedOverride = false;
                Require(engine.OnShotResolved(false, 0, false), "first rim fires");
                Require(!engine.OnShotResolved(false, 0, false), "second rim inside 120ms is throttled");
                Require(engine.LastBlockedReason == "rim-throttle", "block reason is rim-throttle");
                engine.TestNowSeconds = 200.13f;
                Require(engine.OnShotResolved(false, 0, false), "rim fires again after 130ms");

                Require(engine.OnRimImpact(1.0), "first impact fires");
                Require(engine.LastImpactMilliseconds == 9, "impact 1.0 records 9ms (Web formula)");
                Require(!engine.OnRimImpact(1.0), "second impact inside 90ms is throttled");
                Require(engine.LastBlockedReason == "impact-throttle", "block reason is impact-throttle");
                engine.TestNowSeconds = 200.23f;
                Require(engine.OnRimImpact(1.0), "impact fires again after 100ms");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---- Engine: shot priority (clutch > streak > swish; miss is always rim) ----

        private static void VerifyShotPriority()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                engine.TestNowSeconds = 300f;
                engine.MutedOverride = false;
                Require(engine.OnShotResolved(true, 2, false), "plain make fires");
                Require(engine.LastTier == "swish", "streak 2 is a plain swish");
                Require(engine.OnShotResolved(true, 3, false), "streak-3 make fires");
                Require(engine.LastTier == "streak", "streak 3 is a flame");
                Require(engine.OnShotResolved(true, 8, false), "streak-8 make fires");
                Require(engine.LastTier == "streak", "streak 8 is a flame");
                Require(engine.OnShotResolved(true, 3, true), "clutch streak-3 make fires");
                Require(engine.LastTier == "clutch", "clutch beats streak");
                Require(engine.OnShotResolved(false, 5, true), "clutch miss fires");
                Require(engine.LastTier == "rim", "miss is always rim, even on a streak in clutch");
                Require(engine.OnRunEnded(true), "run win fires");
                Require(engine.LastTier == "victory", "run win is victory");
                Require(engine.OnRunEnded(false), "run loss fires");
                Require(engine.LastTier == "lost", "run loss is the lost tier");
                Require(IosHapticsBridge.LastCue == HapticCueKind.BuzzerRumble, "run loss maps to BuzzerRumble (Error)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---- Engine: sweet-zone edge detection (once per charge) ----

        private static void VerifySweetZoneEdge()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                engine.TestNowSeconds = 400f;
                engine.MutedOverride = false;
                Require(engine.TryEnterSweetZone(74, 74, 12), "entering the zone fires");
                Require(!engine.TryEnterSweetZone(74, 74, 12), "staying in the zone does not refire");
                Require(!engine.TryEnterSweetZone(60, 74, 12), "leaving the zone does not fire");
                Require(engine.TryEnterSweetZone(74, 74, 12), "re-entering the zone fires again");
                Require(engine.OnSweetZoneEntered(), "direct sweet-zone trigger fires");
                Require(engine.LastTier == "sweet", "sweet tier recorded");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---- Engine: multi-pulse patterns play out over the test clock ----

        private static void VerifyMultiPulseScheduling()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                engine.TestNowSeconds = 500f;
                engine.MutedOverride = false;
                int before = IosHapticsBridge.TriggerCount;
                Require(engine.OnShotResolved(true, 0, false), "swish fires");
                Require(IosHapticsBridge.TriggerCount == before + 1, "first swish tap fires immediately");
                Require(IosHapticsBridge.LastCue == HapticCueKind.SwishSuccess, "swish tap is SwishSuccess");
                engine.TestNowSeconds = 500.05f;
                engine.PlayDueSteps(500.05f);
                Require(IosHapticsBridge.TriggerCount == before + 1, "second swish tap waits for the 90ms gap");
                engine.TestNowSeconds = 500.09f;
                engine.PlayDueSteps(500.09f);
                Require(IosHapticsBridge.TriggerCount == before + 2, "second swish tap fires at the gap");

                before = IosHapticsBridge.TriggerCount;
                engine.TestNowSeconds = 600f;
                Require(engine.OnRunEnded(true), "victory fires");
                Require(IosHapticsBridge.TriggerCount == before + 1, "first victory pulse fires immediately");
                engine.TestNowSeconds = 600.12f;
                engine.PlayDueSteps(600.12f);
                Require(IosHapticsBridge.TriggerCount == before + 3, "all three victory pulses fire by 120ms (60ms gaps)");

                before = IosHapticsBridge.TriggerCount;
                engine.TestNowSeconds = 700f;
                Require(engine.OnHeroShot(), "hero shot fires");
                Require(IosHapticsBridge.LastCue == HapticCueKind.SweetSpotTick, "hero first pulse is Light");
                engine.TestNowSeconds = 700.04f;
                engine.PlayDueSteps(700.04f);
                Require(IosHapticsBridge.TriggerCount == before + 2, "hero second pulse fires at the 40ms gap");
                Require(IosHapticsBridge.LastCue == HapticCueKind.ReleaseSnap, "hero second pulse is Rigid");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---- Engine: pause drops the in-flight pattern queue (never replayed) ----

        private static void VerifyPauseDropsQueue()
        {
            var go = new GameObject("AiBAIosHapticsCheck");
            var engine = go.AddComponent<AiBAIosHapticsEngine>();
            try
            {
                engine.TestNowSeconds = 800f;
                engine.MutedOverride = false;
                int before = IosHapticsBridge.TriggerCount;
                Require(engine.OnShotResolved(true, 0, false), "swish fires before pause");
                Require(IosHapticsBridge.TriggerCount == before + 1, "first tap fired, second queued");
                engine.PausedOverride = true;
                InvokeUpdate(engine);
                engine.PausedOverride = false;
                engine.TestNowSeconds = 800.09f;
                engine.PlayDueSteps(800.09f);
                Require(IosHapticsBridge.TriggerCount == before + 1, "paused queue is dropped, second tap never fires");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void InvokeUpdate(AiBAIosHapticsEngine engine)
        {
            var update = engine.GetType().GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
            Require(update != null, "engine has private Update");
            update.Invoke(engine, null);
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][TT-11] " + name);
        }
    }
}
