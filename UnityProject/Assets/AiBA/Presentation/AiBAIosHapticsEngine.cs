// TT-11 iOS Taptic Engine: the single haptic authority for TrainingGym.
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Replaces the scattered haptic calls in TrainingGymAudioHaptics (which fired
// SweetSpotTick for BOTH sweet-zone entry and release, fired SwishSuccess for
// BOTH makes and level/run end, fired NOTHING on a miss, and never checked
// mute or pause). Once this engine is mounted and subscribed, it sets
// IsTakeOverActive and TrainingGymAudioHaptics.TriggerHaptic goes silent
// (one-line gate there, TT-05 default-off pattern); without the engine the
// old path is unchanged.
//
// What this engine does:
//   - Subscribes to the live driver's session (SnapshotPublished for the
//     sweet-zone edge, NoticePublished for release / resolve / level / run).
//   - Routes every cue through IosHapticsBridge (no native calls of its own).
//   - Guards every trigger: batchmode, bridge disabled, muted, paused,
//     in-menu. Mute reads the shared "aiba_ios_audio_muted" PlayerPrefs key
//     live (the same key TrainingGymAudioHaptics.ToggleMute writes), so no
//     coupling to the audio object is needed. Pause reads the driver's
//     IsGameplayPaused (PIT-02); a paused pattern queue is dropped, never replayed.
//   - Sweet zone uses the physics zone (CurrentIdealPower / CurrentSweetZone,
//     |power - ideal| <= zone * 0.5), NOT the old hardcoded 0.68..0.80 charge
//     band (TT-02 root cause: HUD hardcoded 68%..80% vs physics).
//   - Clutch uses the session mirror of ClassicRackRush.ClutchWindowActive
//     (battle either side >= 85, or <= 10s left) -- the same predicate Web's
//     hapticClutchNow uses.
//   - Multi-pulse patterns (swish double-tap, clutch, victory, hero, streak)
//     are scheduled through a small queue driven by Update; PlayDueSteps is
//     public so the headless Check can drive time explicitly (EditMode has
//     no Update loop).
//
// What this engine does NOT do:
//   - No audio (that stays with TrainingGymAudioHaptics / the V3 engine).
//   - No true swish-vs-rim-in distinction: RackRushNotice carries made/points
//     only, so made -> swish double-tap and missed -> rim clang. A real swish
//     flag needs ClassicRackRush to publish the first ball-contact kind --
//     Codex/AGY call, not invented here.
//   - No scene wiring: Codex/AGY must mount this MonoBehaviour on an active
//     GameObject in the TrainingGym scene (e.g. next to TrainingGymHudPlaceholder).
//   - No Medium impact cue: Web's 6..28ms impulse gradation is recorded in
//     LastImpactMilliseconds but rendered as Heavy, because the bridge has no
//     Medium cue (Impact style 1). Adding one enum value + one switch case
//     to the bridge is a Codex/AGY one-liner (see report §4).
//
// Test seams (nullable overrides; null = live). Production code never sets them;
// the headless Check drives them so tests never touch the real mute pref.

using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    public sealed class AiBAIosHapticsEngine : MonoBehaviour
    {
        private const string MutePrefKey = "aiba_ios_audio_muted";

        /// <summary>True once this engine has subscribed to a live session. Gates the old
        /// TrainingGymAudioHaptics.TriggerHaptic path so cues never fire twice.</summary>
        public static bool IsTakeOverActive { get; private set; }

        // ---- Test seams (null = live) ----
        public bool? MutedOverride { get; set; }
        public bool? PausedOverride { get; set; }
        public bool? InMenuOverride { get; set; }
        public float? TestNowSeconds { get; set; }

        // ---- Observable state (for the Check and for HUD/debug) ----
        public string LastTier { get; private set; } = string.Empty;
        public string LastBlockedReason { get; private set; } = string.Empty;
        public int FiredPatternCount { get; private set; }
        public int LastImpactMilliseconds { get; private set; }

        /// <summary>Session mirror of ClassicRackRush.ClutchWindowActive (Web hapticClutchNow).</summary>
        public bool ClutchNow
        {
            get
            {
                var session = liveDriver != null ? liveDriver.Session : null;
                if (session == null) return false;
                if (session.Mode == GameModeKind.PercentBattle &&
                    AiBAIosHapticsRules.IsClutchByScore(session.LevelScore, session.OpponentScore)) return true;
                return AiBAIosHapticsRules.IsClutchByTimer(session.Current.remainingTicks);
            }
        }

        private TrainingGymRackRushDriver liveDriver;
        private bool subscribed;
        private long lastRunId;
        private bool sweetSpotPulsed;
        private float lastRimAt = float.MinValue;
        private float lastImpactAt = float.MinValue;

        private struct QueuedPulse
        {
            public HapticPulse Pulse;
            public float Due;
        }

        private readonly List<QueuedPulse> queue = new List<QueuedPulse>();

        private float NowSeconds => TestNowSeconds ?? Time.realtimeSinceStartup;

        private bool IsMuted =>
            MutedOverride ?? (Application.isBatchMode ||
                !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SIMULATOR_UDID")) ||
                PlayerPrefs.GetInt(MutePrefKey, 0) != 0);

        private bool IsPaused =>
            PausedOverride ?? (liveDriver != null && liveDriver.IsGameplayPaused);

        private bool IsInMenu =>
            InMenuOverride ?? (liveDriver != null && liveDriver.IsInMenu);

        private void Start()
        {
            TrySubscribe();
        }

        private void OnEnable()
        {
            // EditMode never runs Start/Update, so the headless Check's engine can
            // never accidentally subscribe to the real scene's session: only
            // re-subscribe on enable while actually playing.
            if (Application.isPlaying) TrySubscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (liveDriver == null) TrySubscribe();
            if (IsPaused)
            {
                // Paused patterns are dropped, never replayed on resume.
                queue.Clear();
                return;
            }
            PlayDueSteps(NowSeconds);
        }

        // ---- Session wiring ----

        private bool TrySubscribe()
        {
            if (subscribed) return true;
            if (liveDriver == null) liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (liveDriver == null || liveDriver.Session == null) return false;
            liveDriver.Session.SnapshotPublished += HandleSnapshot;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
            IsTakeOverActive = true;
            return true;
        }

        private void Unsubscribe()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.SnapshotPublished -= HandleSnapshot;
                liveDriver.Session.NoticePublished -= HandleNotice;
            }
            subscribed = false;
            IsTakeOverActive = false;
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                lastRunId = snapshot.runId;
                sweetSpotPulsed = false;
                queue.Clear();
            }
            if (snapshot.runId <= 0) return;
            if (liveDriver == null || liveDriver.Session == null) return;

            if (snapshot.phase == RackRushPhase.Charging)
            {
                double power = liveDriver.Session.Charge01 * 100.0;
                if (TryEnterSweetZone(power, liveDriver.Session.CurrentIdealPower, liveDriver.Session.CurrentSweetZone))
                    OnSweetZoneEntered();
            }
            else
            {
                sweetSpotPulsed = false;
            }
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.runId <= 0) return;
            switch (notice.kind)
            {
                case RackRushEvent.BallReleased:
                    OnRelease();
                    break;

                case RackRushEvent.ShotResolved:
                    int streak = liveDriver != null && liveDriver.Session != null
                        ? liveDriver.Session.CurrentStreak
                        : 0;
                    OnShotResolved(notice.made, streak, ClutchNow);
                    break;

                case RackRushEvent.LevelEnded:
                    OnLevelEnded();
                    break;

                case RackRushEvent.RunEnded:
                    if (liveDriver != null && liveDriver.Session != null &&
                        liveDriver.Session.Mode == GameModeKind.PercentBattle)
                        OnRunEnded(liveDriver.Session.LevelScore > liveDriver.Session.OpponentScore);
                    else
                        OnLevelEnded();
                    break;
            }
        }

        // ---- Public triggers (return false when blocked; see LastBlockedReason) ----

        public bool OnSweetZoneEntered() =>
            TryFire(AiBAIosHapticsRules.SweetZonePattern(), "sweet");

        public bool OnRelease() =>
            TryFire(AiBAIosHapticsRules.ReleasePattern(), "release");

        public bool OnShotResolved(bool made, int streak, bool clutch)
        {
            if (!made) return TryFire(AiBAIosHapticsRules.RimPattern(), "rim");
            if (clutch) return TryFire(AiBAIosHapticsRules.ClutchMakePattern(), "clutch");
            if (AiBAIosHapticsRules.IsStreakFlame(streak)) return TryFire(AiBAIosHapticsRules.StreakFlamePattern(), "streak");
            return TryFire(AiBAIosHapticsRules.SwishPattern(), "swish");
        }

        public bool OnLevelEnded() =>
            TryFire(AiBAIosHapticsRules.LevelEndPattern(), "level");

        public bool OnRunEnded(bool won) =>
            TryFire(won ? AiBAIosHapticsRules.VictoryPattern() : AiBAIosHapticsRules.RunLostPattern(), won ? "victory" : "lost");

        public bool OnHeroShot() =>
            TryFire(AiBAIosHapticsRules.HeroShotPattern(), "hero");

        public bool OnRimImpact(double impulse)
        {
            LastImpactMilliseconds = AiBAIosHapticsRules.ImpactMilliseconds(impulse);
            return TryFire(AiBAIosHapticsRules.RimPattern(), "impact");
        }

        /// <summary>Edge detector: true only on the frame power crosses INTO the sweet zone.
        /// Public so the Check can drive it without a live session.</summary>
        public bool TryEnterSweetZone(double power, double idealPower, double sweetZone)
        {
            bool inside = AiBAIosHapticsRules.IsInSweetZone(power, idealPower, sweetZone);
            bool entered = inside && !sweetSpotPulsed;
            sweetSpotPulsed = inside;
            return entered;
        }

        // ---- Firing ----

        private bool TryFire(HapticPattern pattern, string tier)
        {
            if (pattern.PulseCount == 0) { LastBlockedReason = "empty-pattern"; return false; }
            if (Application.isBatchMode && !MutedOverride.HasValue) { LastBlockedReason = "batchmode"; return false; }
            if (!IosHapticsBridge.Enabled) { LastBlockedReason = "bridge-disabled"; return false; }
            if (IsMuted) { LastBlockedReason = "muted"; return false; }
            if (IsPaused) { LastBlockedReason = "paused"; return false; }
            if (IsInMenu) { LastBlockedReason = "in-menu"; return false; }

            float now = NowSeconds;
            if (tier == "rim" && now - lastRimAt < AiBAIosHapticsRules.RimThrottleMilliseconds / 1000f)
            {
                LastBlockedReason = "rim-throttle";
                return false;
            }
            if (tier == "impact" && now - lastImpactAt < AiBAIosHapticsRules.ImpactThrottleMilliseconds / 1000f)
            {
                LastBlockedReason = "impact-throttle";
                return false;
            }
            if (tier == "rim") lastRimAt = now;
            if (tier == "impact") lastImpactAt = now;

            float due = now;
            for (int i = 0; i < pattern.Pulses.Length; i++)
            {
                queue.Add(new QueuedPulse { Pulse = pattern.Pulses[i], Due = due });
                due += pattern.GapMilliseconds / 1000f;
            }
            LastTier = tier;
            LastBlockedReason = string.Empty;
            FiredPatternCount++;
            PlayDueSteps(now);
            return true;
        }

        /// <summary>Fire every queued pulse whose time has come. Public so the headless
        /// Check can drive the pattern clock explicitly (EditMode has no Update loop).</summary>
        public void PlayDueSteps(float now)
        {
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                if (queue[i].Due <= now)
                {
                    FirePulse(queue[i].Pulse);
                    queue.RemoveAt(i);
                }
            }
        }

        private static void FirePulse(HapticPulse pulse)
        {
            switch (pulse)
            {
                case HapticPulse.Light: IosHapticsBridge.Trigger(HapticCueKind.SweetSpotTick); break;
                case HapticPulse.Rigid: IosHapticsBridge.Trigger(HapticCueKind.ReleaseSnap); break;
                case HapticPulse.Heavy: IosHapticsBridge.Trigger(HapticCueKind.RimClang); break;
                case HapticPulse.Success: IosHapticsBridge.Trigger(HapticCueKind.SwishSuccess); break;
                case HapticPulse.Error: IosHapticsBridge.Trigger(HapticCueKind.BuzzerRumble); break;
            }
        }
    }
}
