// TT-03 EditMode check: AiBAVenueAudioEngineV3 (Web audio engine v3).
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Headless editor check; no scene or device is required. Follows the repo's
// existing check convention (static Run() + Require, same as ClassicRackRushCheck
// / LastShotRulesCheck): this project has no NUnit tests, so these checks are
// plain static entry points run from the editor, not [Test] methods.
//
// Coverage is written to stay green whether or not the 182 TT-03 audio files
// have been copied into Resources/AiBA/Audio/ yet: clip-dependent assertions
// accept either "clip loaded" or "clip recorded missing", while table / gate /
// selection assertions use the engine's own records (lastVariant, bedTargets,
// MissingClipNames) and reflection on its private Web tables.
//
// Known divergence, locked in on purpose: the engine's chain/soft split keys off
// VenueAudioProfile.ForVenue().UsesChainNetSfx, which is true for 13 of 15 venues
// (only Indoor / Theater90s are soft). Web's netMat is chain for only 4 venues
// (walkingCastle / flowerCourt / rainforest / christmasEve). These tests assert
// the engine follows the profile 1:1; aligning the profile with Web is a
// separate decision for Codex / AGY, not something this check invents.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AiBA.Contracts;
using AiBA.Presentation;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class AiBAVenueAudioEngineV3Check
    {
        public static void Run()
        {
            VerifyConstants();
            VerifyCommentaryTables();
            VerifyVenueBedsTable();
            VerifyVoiceSpaceAndRoles();
            VerifySurfaceTable();
            VerifyProfileChainFlags();
            VerifyCommentaryGate();
            VerifyChainSoftSplit();
            VerifyPauseDuckAndSwitches();
            VerifyVenueBedsRuntime();
            VerifyMissingClipPath();
            VerifyPrewarmCoversCoreClips();
            Debug.Log("[AiBA][TT-03] PASS AiBAVenueAudioEngineV3: constants, commentary pools, beds, voice-space gate, chain/soft split, pause duck, missing-clip path");
        }

        // ---- Web-locked constants (audio.js) ----

        private static void VerifyConstants()
        {
            Type type = typeof(AiBAVenueAudioEngineV3);
            Require(Math.Abs(GetConstFloat(type, "PauseDuckLevel") - 0.45f) < 0.0001f, "PAUSE_DUCK is 0.45 (audio.js)");
            Require(Math.Abs(GetConstFloat(type, "PauseDuckRampSeconds") - 0.14f) < 0.0001f, "pause duck ramp is 0.14s");
            Require(Math.Abs(GetConstFloat(type, "BedFadeSeconds") - 0.36f) < 0.0001f, "bed crossfade tau is 0.36s");
            Require(GetConstString(type, "ResourceRoot") == "AiBA/Audio/", "ResourceRoot is AiBA/Audio/");
            Require(GetConstString(type, "MutePrefKey") == "aiba_ios_audio_muted", "mute shares the Haptics PlayerPrefs key");
        }

        // ---- Commentary / fixed-line / countdown tables (audio.js AUDIO_EVENTS) ----

        private static void VerifyCommentaryTables()
        {
            Type type = typeof(AiBAVenueAudioEngineV3);
            var pools = (Dictionary<string, string[]>)GetStaticField(type, "CommentaryPools");
            Require(pools.Count == 36, "commentary pools cover 36 events (47 AUDIO_EVENTS minus dna_* dead code, see REPORT)");
            foreach (var pair in pools)
            {
                Require(!pair.Key.StartsWith("dna_", StringComparison.Ordinal), "no dead dna_* event in the pool table");
                Require(pair.Value != null && pair.Value.Length >= 1, "pool " + pair.Key + " is non-empty");
                foreach (string clip in pair.Value)
                    Require(!string.IsNullOrEmpty(clip), "pool " + pair.Key + " has no empty clip name");
            }
            Require(PoolIs(pools, "contest_start", "p_contest_start_01_en", "p_contest_start_02_en", "p_contest_start_03_en"), "contest_start pool is the 3 web clips");
            Require(pools["lastshot_make"].Length == 5, "lastshot_make pool has 5 clips");
            Require(pools["speed100_25"].Length == 2, "speed100_25 pool has 2 clips");
            Require(pools["contest_champion"].Length == 2, "contest_champion pool has 2 clips");

            var fixedLines = (Dictionary<string, string[]>)GetStaticField(type, "FixedLines");
            Require(fixedLines.Count == 24, "fixed VOICE_CLIPS table has 24 friendly ids");
            Require(PoolIs(fixedLines, "money_ball", "dj_02_en"), "money_ball fixed line is dj_02_en");
            Require(PoolIs(fixedLines, "hot_hand", "dj_04_en"), "hot_hand fixed line is dj_04_en");
            Require(fixedLines["rival_pregame"].Length == 6, "rival_pregame has 6 clips");

            var countdown = (string[])GetStaticField(type, "PregameCountdownClips");
            Require(countdown.Length == 6, "pregame countdown has 6 clips");
            foreach (string clip in countdown)
                Require(clip.StartsWith("pre_countdown_", StringComparison.Ordinal), "countdown clip " + clip + " is a pre_countdown clip");
        }

        private static bool PoolIs(Dictionary<string, string[]> table, string key, params string[] expected)
        {
            if (!table.TryGetValue(key, out string[] pool) || pool.Length != expected.Length) return false;
            for (int i = 0; i < expected.Length; i++)
                if (pool[i] != expected[i]) return false;
            return true;
        }

        // ---- Per-venue ambience beds (court-audio.js beds / levels()) ----

        private static void VerifyVenueBedsTable()
        {
            Type type = typeof(AiBAVenueAudioEngineV3);
            var beds = (Dictionary<VenuePresetKind, KeyValuePair<string, float>[]>)GetStaticField(type, "VenueBeds");
            Require(beds.Count == 8, "bed table covers 8 venues");
            Require(BedIs(beds, VenuePresetKind.FlowerCourt, "meadow-wind", 0.14f, "meadow-birds", 0.36f), "flowerCourt beds are wind .14 / birds .36");
            Require(beds[VenuePresetKind.WalkingCastle].Length == 4, "walkingCastle has 4 bed tracks");
            Require(BedIs(beds, VenuePresetKind.Rainforest, "forest-day", 0.64f), "rainforest day bed is forest-day .64");
            Require(BedIs(beds, VenuePresetKind.RainyCourt, "rain-light-loop", 0.19f), "rainyCourt bed is rain loop .19");
            Require(BedIs(beds, VenuePresetKind.LunarCrater, "moon-suit", 0.34f, "lunar-space-static", 0.28f), "lunar beds are moon-suit .34 / static .28 (suppressed at runtime by the vacuum profile)");
        }

        private static bool BedIs(Dictionary<VenuePresetKind, KeyValuePair<string, float>[]> beds, VenuePresetKind venue, params object[] expected)
        {
            if (!beds.TryGetValue(venue, out var tracks) || tracks.Length != expected.Length / 2) return false;
            for (int i = 0; i < tracks.Length; i++)
            {
                if (tracks[i].Key != (string)expected[i * 2]) return false;
                if (Math.Abs(tracks[i].Value - (float)expected[i * 2 + 1]) > 0.0001f) return false;
            }
            return true;
        }

        // ---- Voice spaces + clip roles (court-audio.js voice() / playAudioEvent roleGuess) ----

        private static void VerifyVoiceSpaceAndRoles()
        {
            Type type = typeof(AiBAVenueAudioEngineV3);
            Require(VoiceSpaceFor(type, VenuePresetKind.Indoor) == AiBAVenueAudioEngineV3.VoiceSpace.Arena, "indoor is arena voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.Theater90s) == AiBAVenueAudioEngineV3.VoiceSpace.Arena, "theater90s is arena voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.Rainforest) == AiBAVenueAudioEngineV3.VoiceSpace.Forest, "rainforest is forest voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.LunarCrater) == AiBAVenueAudioEngineV3.VoiceSpace.Radio, "lunarCrater is radio voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.FlowerCourt) == AiBAVenueAudioEngineV3.VoiceSpace.Open, "flowerCourt is open voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.MedCliff) == AiBAVenueAudioEngineV3.VoiceSpace.Open, "medCliff is open voice space");
            Require(VoiceSpaceFor(type, VenuePresetKind.ChristmasEve) == AiBAVenueAudioEngineV3.VoiceSpace.Open, "christmasEve is open voice space");

            Require(RoleForClip(type, "dj_02_en") == AiBAVenueAudioEngineV3.CommentaryRole.Dj, "dj_ clips resolve to DJ");
            Require(RoleForClip(type, "r_pre_01") == AiBAVenueAudioEngineV3.CommentaryRole.Player, "r_ clips resolve to Player");
            Require(RoleForClip(type, "p_01_en") == AiBAVenueAudioEngineV3.CommentaryRole.Pa, "p_ clips resolve to PA");
        }

        private static AiBAVenueAudioEngineV3.VoiceSpace VoiceSpaceFor(Type type, VenuePresetKind venue)
        {
            var method = type.GetMethod("VoiceSpaceFor", BindingFlags.NonPublic | BindingFlags.Static);
            Require(method != null, "V3 has private static VoiceSpaceFor");
            return (AiBAVenueAudioEngineV3.VoiceSpace)method.Invoke(null, new object[] { venue });
        }

        private static AiBAVenueAudioEngineV3.CommentaryRole RoleForClip(Type type, string clipBaseName)
        {
            var method = type.GetMethod("RoleForClip", BindingFlags.NonPublic | BindingFlags.Static);
            Require(method != null, "V3 has private static RoleForClip");
            return (AiBAVenueAudioEngineV3.CommentaryRole)method.Invoke(null, new object[] { clipBaseName });
        }

        // ---- Court surfaces (court-audio.js courts{} foot/ball per venue) ----

        private static void VerifySurfaceTable()
        {
            Type type = typeof(AiBAVenueAudioEngineV3);
            var method = type.GetMethod("SurfaceFor", BindingFlags.NonPublic | BindingFlags.Static);
            Require(method != null, "V3 has private static SurfaceFor");
            Require(SurfaceField(method, VenuePresetKind.FlowerCourt, "FootClip") == "foot-grass", "flowerCourt foot is grass");
            Require(SurfaceField(method, VenuePresetKind.FlowerCourt, "BallClip") == "ball-soft", "flowerCourt ball is soft");
            Require(SurfaceField(method, VenuePresetKind.LunarCrater, "FootClip") == "foot-moon", "lunar foot is moon dust");
            Require(SurfaceField(method, VenuePresetKind.LunarCrater, "BallClip") == "ball-moon-dust", "lunar ball is moon dust");
            Require(SurfaceField(method, VenuePresetKind.Indoor, "FootClip") == "foot-wood", "indoor default foot is wood");
            Require(SurfaceField(method, VenuePresetKind.Indoor, "BallClip") == "ball-hard", "indoor default ball is hard");
        }

        private static string SurfaceField(MethodInfo method, VenuePresetKind venue, string fieldName)
        {
            object surface = method.Invoke(null, new object[] { venue });
            var field = surface.GetType().GetField(fieldName);
            Require(field != null, "CourtSurface has " + fieldName);
            return (string)field.GetValue(surface);
        }

        // ---- Chain-net profile flags (the engine keys its split off these) ----

        private static void VerifyProfileChainFlags()
        {
            Require(!VenueAudioProfile.ForVenue(VenuePresetKind.Indoor).UsesChainNetSfx, "indoor is a soft-net venue");
            Require(!VenueAudioProfile.ForVenue(VenuePresetKind.Theater90s).UsesChainNetSfx, "theater90s is a soft-net venue");
            Require(VenueAudioProfile.ForVenue(VenuePresetKind.WalkingCastle).UsesChainNetSfx, "walkingCastle is a chain-net venue");
            Require(VenueAudioProfile.ForVenue(VenuePresetKind.FlowerCourt).UsesChainNetSfx, "flowerCourt is a chain-net venue");
            Require(VenueAudioProfile.ForVenue(VenuePresetKind.Rainforest).UsesChainNetSfx, "rainforest is a chain-net venue");
            Require(VenueAudioProfile.ForVenue(VenuePresetKind.ChristmasEve).UsesChainNetSfx, "christmasEve is a chain-net venue");
            Require(VenueAudioProfile.ForVenue(VenuePresetKind.LunarCrater).SuppressAmbientInVacuum, "lunarCrater suppresses ambience in vacuum");
            Require(!VenueAudioProfile.ForVenue(VenuePresetKind.Indoor).SuppressAmbientInVacuum, "indoor does not suppress ambience");
            Require(VenueAudioProfile.CoreAudioResources.Length == 12, "core audio resource list has the 12 clips already imported");
            foreach (string resource in VenueAudioProfile.CoreAudioResources)
                Require(resource.StartsWith("AiBA/Audio/", StringComparison.Ordinal), "core resource " + resource + " lives under AiBA/Audio/");
        }

        // ---- Commentary gate (public behaviour, no clip needed) ----

        private static void VerifyCommentaryGate()
        {
            var engine = CreateEngine();
            try
            {
                // PA/DJ are blocked outside arena voice space, before any clip load.
                engine.SetVenueAmbience(VenuePresetKind.FlowerCourt);
                Require(!engine.PlayCommentary("contest_start", AiBAVenueAudioEngineV3.CommentaryRole.Pa), "PA commentary is blocked on flowerCourt");
                Require(!engine.PlayCommentary("contest_start", AiBAVenueAudioEngineV3.CommentaryRole.Dj), "DJ commentary is blocked on flowerCourt");
                Require(!MissingContainsAny(engine, "p_contest_start_01_en", "p_contest_start_02_en", "p_contest_start_03_en"), "blocked commentary never reaches the clip loader");
                Require(!engine.PlayCommentary("no_such_event"), "unknown commentary event returns false");
                Require(!engine.PlayCommentary("no_such_event", AiBAVenueAudioEngineV3.CommentaryRole.Pa), "unknown commentary event returns false for an explicit role too");

                // A Player-role line on the same open venue passes the gate and
                // reaches the loader (clip present -> played, clip absent -> recorded missing).
                Require(ReachesLoad(engine, () => engine.PlayCommentary("contest_start", AiBAVenueAudioEngineV3.CommentaryRole.Player),
                    "p_contest_start_01_en", "p_contest_start_02_en", "p_contest_start_03_en"), "Player commentary passes the gate on flowerCourt");

                // Muted engines refuse everything without touching the loader.
                engine.SetMuted(true);
                Require(!engine.PlayCommentary("contest_start"), "muted engine refuses commentary");
                Require(!engine.PlayFixedLine("money_ball"), "muted engine refuses fixed lines");
                engine.SetMuted(false);

                // PA on an arena venue passes the gate and reaches the loader.
                engine.SetVenueAmbience(VenuePresetKind.Indoor);
                Require(ReachesLoad(engine, () => engine.PlayCommentary("contest_start", AiBAVenueAudioEngineV3.CommentaryRole.Pa),
                    "p_contest_start_01_en", "p_contest_start_02_en", "p_contest_start_03_en"), "PA commentary passes the gate on indoor");
            }
            finally { DestroyEngine(engine); }
        }

        // ---- Chain / soft net split (observed through the variant record) ----

        private static void VerifyChainSoftSplit()
        {
            var engine = CreateEngine();
            try
            {
                engine.PlayShotFeedback(AiBAVenueAudioEngineV3.ShotFeedbackKind.Net, true, 0.5f, VenuePresetKind.WalkingCastle);
                Require(LastVariantIs(engine, "swish", "chain-swish-01", "chain-swish-02"), "chain venue net picks a chain-swish clip");
                engine.PlayShotFeedback(AiBAVenueAudioEngineV3.ShotFeedbackKind.Net, true, 0.5f, VenuePresetKind.Indoor);
                Require(LastVariantIs(engine, "swish", "swish-01", "swish-02", "swish-03"), "soft venue net picks a soft swish clip");
                engine.PlayShotFeedback(AiBAVenueAudioEngineV3.ShotFeedbackKind.Rim, false, 0.5f, VenuePresetKind.Rainforest);
                Require(LastVariantIs(engine, "clank", "chain-rim-clank-01", "chain-rim-clank-02"), "chain venue rim picks a chain clank clip");
                engine.PlayShotFeedback(AiBAVenueAudioEngineV3.ShotFeedbackKind.Rim, false, 0.5f, VenuePresetKind.Theater90s);
                Require(LastVariantIs(engine, "clank", "rim-miss-01", "rim-miss-02"), "soft venue rim picks a soft clank clip");
            }
            finally { DestroyEngine(engine); }
        }

        private static bool LastVariantIs(AiBAVenueAudioEngineV3 engine, string group, params string[] allowed)
        {
            var lastVariant = GetInstanceField<Dictionary<string, string>>(engine, "lastVariant");
            if (!lastVariant.TryGetValue(group, out string pick)) return false;
            return Array.IndexOf(allowed, pick) >= 0;
        }

        // ---- Pause duck + runtime switches ----

        private static void VerifyPauseDuckAndSwitches()
        {
            var engine = CreateEngine();
            try
            {
                Require(!GetInstanceField<bool>(engine, "pauseDuck"), "pause duck starts off");
                engine.SetPausedDuck(true);
                Require(GetInstanceField<bool>(engine, "pauseDuck"), "SetPausedDuck(true) arms the duck");
                engine.SetPausedDuck(false);
                Require(!GetInstanceField<bool>(engine, "pauseDuck"), "SetPausedDuck(false) clears the duck");

                Require(!engine.TakeOverShotFeedback, "shot-feedback takeover starts off (no double sound)");
                engine.SetTakeOverShotFeedback(true);
                Require(engine.TakeOverShotFeedback, "takeover can be enabled at runtime");
                engine.SetTakeOverShotFeedback(false);
                Require(!engine.TakeOverShotFeedback, "takeover can be disabled at runtime");

                engine.SetMuted(true);
                Require(engine.IsMuted, "SetMuted(true) mutes");
                engine.SetMuted(false);
                Require(!engine.IsMuted, "SetMuted(false) unmutes");

                engine.SetCrowdHeat(2f);
                Require(Math.Abs(GetInstanceField<float>(engine, "crowdHeat") - 1f) < 0.0001f, "crowd heat clamps to 1");
                engine.SetCrowdHeat(-1f);
                Require(Math.Abs(GetInstanceField<float>(engine, "crowdHeat")) < 0.0001f, "crowd heat clamps to 0");
                engine.SetFinalRun(true);
                Require(GetInstanceField<bool>(engine, "finalRun"), "final run flag is stored");
            }
            finally { DestroyEngine(engine); }
        }

        // ---- Venue beds at runtime (bedTargets) ----

        private static void VerifyVenueBedsRuntime()
        {
            var engine = CreateEngine();
            try
            {
                engine.SetVenueAmbience(VenuePresetKind.FlowerCourt);
                var beds = GetInstanceField<Dictionary<string, float>>(engine, "bedTargets");
                Require(BedTargetIs(beds, "meadow-wind", 0.14f), "flowerCourt bed meadow-wind is 0.14");
                Require(BedTargetIs(beds, "meadow-birds", 0.36f), "flowerCourt bed meadow-birds is 0.36");

                engine.SetVenueAmbience(VenuePresetKind.Rainforest);
                beds = GetInstanceField<Dictionary<string, float>>(engine, "bedTargets");
                Require(BedTargetIs(beds, "forest-day", 0.64f), "rainforest day bed is forest-day 0.64");
                Require(BedTargetIs(beds, "forest-night", 0f), "rainforest night bed is off by day");
                engine.SetRainforestNight(true);
                beds = GetInstanceField<Dictionary<string, float>>(engine, "bedTargets");
                Require(BedTargetIs(beds, "forest-night", 0.74f), "rainforest night bed is forest-night 0.74");
                Require(BedTargetIs(beds, "forest-day", 0f), "rainforest day bed is off at night");

                var lunarEngine = CreateEngine();
                try
                {
                    lunarEngine.SetVenueAmbience(VenuePresetKind.LunarCrater);
                    var lunarBeds = GetInstanceField<Dictionary<string, float>>(lunarEngine, "bedTargets");
                    Require(!lunarBeds.ContainsKey("moon-suit") && !lunarBeds.ContainsKey("lunar-space-static"), "lunar beds stay suppressed by the vacuum profile");
                }
                finally { DestroyEngine(lunarEngine); }
            }
            finally { DestroyEngine(engine); }
        }

        private static bool BedTargetIs(Dictionary<string, float> beds, string key, float expected)
        {
            return beds.TryGetValue(key, out float level) && Math.Abs(level - expected) < 0.0001f;
        }

        // ---- Missing-clip path (LoadClip) ----

        private static void VerifyMissingClipPath()
        {
            var engine = CreateEngine();
            try
            {
                Require(engine.LoadedClipCount == 0, "fresh engine has loaded no clips");
                Require(engine.MissingClipNames.Count == 0, "fresh engine has no missing clips recorded");
                Require(!engine.PlayVoiceClip("zz_no_such_clip_12345", AiBAVenueAudioEngineV3.CommentaryRole.Pa), "a clip that never exists returns false");
                Require(engine.MissingClipNames.Contains("zz_no_such_clip_12345"), "the missing clip is recorded by base name");
                Require(!engine.PlayFixedLine("no_such_line"), "unknown fixed line returns false");
            }
            finally { DestroyEngine(engine); }
        }

        private static void VerifyPrewarmCoversCoreClips()
        {
            string[] core =
            {
                "chain-swish-01", "chain-swish-02", "chain-rim-make", "chain-rim-clank-01", "chain-rim-clank-02",
                "swish-01", "swish-02", "swish-03", "rim-make-01", "rim-miss-01", "rim-miss-02",
                "nba-rim-01", "nba-rim-02", "nba-rim-make", "nba-board-01", "nba-board-02", "nba-board-03",
                "bounce-indoor-01", "bounce-indoor-02", "bounce-sequence-indoor-01"
            };
            var engine = CreateEngine();
            try
            {
                engine.Prewarm();
                var cache = GetInstanceField<Dictionary<string, AudioClip>>(engine, "clipCache");
                foreach (string name in core)
                    Require(cache.ContainsKey(name) || engine.MissingClipNames.Contains(name), "prewarm accounts for core clip " + name + " (loaded or recorded missing)");
            }
            finally { DestroyEngine(engine); }
        }

        // ---- Helpers ----

        private static AiBAVenueAudioEngineV3 CreateEngine()
        {
            var go = new GameObject("AiBAVenueAudioEngineV3Check");
            var engine = go.AddComponent<AiBAVenueAudioEngineV3>();
            engine.SetMuted(false);
            return engine;
        }

        private static void DestroyEngine(AiBAVenueAudioEngineV3 engine)
        {
            if (engine != null) UnityEngine.Object.DestroyImmediate(engine.gameObject);
        }

        private static bool MissingContainsAny(AiBAVenueAudioEngineV3 engine, params string[] names)
        {
            foreach (string name in names)
                if (engine.MissingClipNames.Contains(name)) return true;
            return false;
        }

        /// <summary>
        /// True when the call reached the clip loader: either a clip loaded
        /// (files already copied) or one of the expected names was recorded
        /// missing (files not yet copied). Stable in both states.
        /// </summary>
        private static bool ReachesLoad(AiBAVenueAudioEngineV3 engine, Func<bool> call, params string[] expectedNames)
        {
            int loadedBefore = engine.LoadedClipCount;
            bool played = call();
            if (played || engine.LoadedClipCount > loadedBefore) return true;
            return MissingContainsAny(engine, expectedNames);
        }

        private static object GetStaticField(Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Require(field != null, "V3 has private static " + name);
            return field.GetValue(null);
        }

        private static T GetInstanceField<T>(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Require(field != null, "V3 has private field " + name);
            return (T)field.GetValue(target);
        }

        private static float GetConstFloat(Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Require(field != null && field.IsLiteral, "V3 has private const " + name);
            return (float)field.GetRawConstantValue();
        }

        private static string GetConstString(Type type, string name)
        {
            var field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Require(field != null && field.IsLiteral, "V3 has private const " + name);
            return (string)field.GetRawConstantValue();
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][TT-03] " + name);
        }
    }
}
