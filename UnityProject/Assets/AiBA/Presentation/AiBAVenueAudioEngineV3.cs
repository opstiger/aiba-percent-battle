using System;
using System.Collections;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// TT-03 (Wave 2, P0) - Web audio engine v3 port, 1:1 from frozen web v2.49.16.
    /// Agent: Muse (tt) / Model: Muse Spark / 2026-12-06.
    ///
    /// Sources (web):
    /// - src/audio.js (v3 engine: EXT_DEFAULT_VOLUME, GAMEPLAY_SFX_KEYS, AUDIO_EVENTS,
    ///   PAUSE_DUCK=.45, applyBusDuck, voiceDuckForRole, syncSceneAmbience, playAudioEvent)
    /// - src/audio/hoop-audio.js (AIBAHoopAudio.trigger: rim/board/net modal synth +
    ///   sample fallback; netMat "chain" for walkingCastle / flowerCourt / rainforest /
    ///   christmasEve, soft nylon otherwise)
    /// - src/audio/court-audio.js (AIBACourtAudio: per-venue beds, foot/ball/catch/pickup/
    ///   release/effort/land/pant/exclaim cues, 3-take slots, voice spaces)
    /// - src/assets-manifest.js (EXT_AUDIO key -&gt; file mapping)
    ///
    /// Fixes 1:1 audit F08 (venue ambience), F09 (shot/make/rim/board SFX, incl. the
    /// chain-vs-soft net split the old engine flattened to one pitch shift) and F11
    /// (commentary: 47 AUDIO_EVENTS were entirely missing in Unity).
    ///
    /// Division of labour (do NOT duplicate):
    /// - TrainingGymAudioHaptics keeps: menu BGM, indoor crowd murmur loop, its shot
    ///   SFX (swish-01/02, rim-miss-01, bounce-indoor-01, horn, whistle, shoe squeak)
    ///   and haptics. It also owns the runtime AudioListener fallback (NIGHT-01).
    ///   This engine never creates an AudioListener; it only warns if none is enabled.
    /// - IndoorArenaAtmosphere has no audio wiring; nothing to coordinate there.
    /// - This engine adds: per-venue ambience beds, chain/soft net selection, court
    ///   cues (foot/ball/hand/effort/land/pant/exclaim), commentary event pools +
    ///   fixed lines, pregame countdown, final crowd, pause duck + commentary duck.
    ///
    /// Shot-feedback cutover (needs Codex, one small change, see REPORT):
    /// - PlayShotFeedback is the canonical path, but TrainingGymAudioHaptics still
    ///   plays its own ShotResolved / BallReleased / BallReady sounds. Until Codex
    ///   gates those three cases in TrainingGymAudioHaptics.HandleNotice, keep
    ///   takeOverShotFeedback = false (default) so nothing double-plays. After the
    ///   gate, set takeOverShotFeedback = true and this engine takes over those three
    ///   notices; IndoorShotLauncher should additionally call NotifyShotResolved with
    ///   the clean-swish flag (RackRushNotice carries no such flag).
    ///
    /// All clips load lazily from Resources/AiBA/Audio/ (same folder the 12 core clips
    /// already live in). Missing clips log one warning each and are skipped.
    /// NOT compiled on Mac: Codex/AGY must verify in Unity (see REPORT).
    /// </summary>
    public sealed class AiBAVenueAudioEngineV3 : MonoBehaviour
    {
        // ------------------------------------------------------------------
        // Public API types (names follow the web event ids where possible).
        // ------------------------------------------------------------------

        public enum ShotFeedbackKind { Rim, RimMake, Board, Net, Bounce }

        public enum CourtCueKind
        {
            Foot, Ball, Catch, Pickup, Release, Effort, Land, Pant, ExclaimMake, ExclaimMiss, Crowd
        }

        public enum CommentaryRole { Auto, Pa, Dj, Player }

        /// <summary>Web sceneVoiceSpace(): arena = full broadcast, open/forest = no PA/DJ, radio = lunar.</summary>
        public enum VoiceSpace { Arena, Open, Forest, Radio }

        // Web audio.js: PAUSE_DUCK=.45; voiceDuckForRole: pa/dj 2100-2300ms depth .56-.58,
        // player/rival 1450ms depth .72.
        private const float PauseDuckLevel = 0.45f;
        private const float PauseDuckRampSeconds = 0.14f;
        private const float BedFadeSeconds = 0.36f;
        private const string MutePrefKey = "aiba_ios_audio_muted";
        private const string ResourceRoot = "AiBA/Audio/";

        [SerializeField] private bool takeOverShotFeedback;
        [SerializeField] private bool prewarmOnStart = true;
        [SerializeField] private bool rainforestNight;

        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private VenuePresetKind lastVenueId = VenuePresetKind.Indoor;

        private AudioSource sfxSource;
        private AudioSource voiceSource;
        private AudioSource crowdCheerSource;
        private readonly List<AudioSource> cueSources = new List<AudioSource>(3);
        private int cueRoundRobin;
        private readonly Dictionary<string, AudioSource> bedSources = new Dictionary<string, AudioSource>();
        private readonly Dictionary<string, float> bedTargets = new Dictionary<string, float>();

        private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        private readonly HashSet<string> missingClips = new HashSet<string>();
        private readonly Dictionary<string, string> lastVariant = new Dictionary<string, string>();

        private bool pauseDuck;
        private float voiceDuckDepth = 1f;
        private float voiceDuckUntil;
        private float crowdHeat;
        private bool finalRun;
        private float lastDriverShotTime = -10f;
        private float mutePollTimer;
        private bool subscribed;

        public bool IsMuted { get; private set; }
        public int LoadedClipCount { get; private set; }
        public IReadOnlyCollection<string> MissingClipNames => missingClips;
        public bool TakeOverShotFeedback => takeOverShotFeedback;

        // ------------------------------------------------------------------
        // Web tables, ported 1:1 (audio.js AUDIO_EVENTS minus dna_* which the
        // audit found uncalled/dead in Web itself; contest + lastshot kept).
        // ------------------------------------------------------------------

        private static readonly Dictionary<string, string[]> CommentaryPools =
            new Dictionary<string, string[]>
            {
                { "contest_start", new[] { "p_contest_start_01_en", "p_contest_start_02_en", "p_contest_start_03_en" } },
                { "contest_opponent_intro", new[] { "r_contest_intro_01_en", "r_contest_intro_02_en", "r_contest_intro_03_en" } },
                { "contest_host_intro", new[] { "p_contest_intro_04_en", "p_contest_intro_05_en" } },
                { "contest_moneyrack", new[] { "dj_contest_moneyrack_01_en", "dj_contest_moneyrack_02_en", "dj_contest_moneyrack_03_en" } },
                { "contest_finalrack", new[] { "p_contest_finalrack_01_en", "p_contest_finalrack_02_en", "p_contest_finalrack_03_en" } },
                { "contest_final10", new[] { "p_contest_final10_01_en", "p_contest_final10_02_en", "p_contest_final10_03_en", "p_contest_final10_04_en" } },
                { "contest_advance", new[] { "p_contest_advance_01_en", "p_contest_advance_02_en" } },
                { "contest_eliminated", new[] { "p_contest_advance_03_en", "p_contest_advance_04_en" } },
                { "contest_finals_start", new[] { "p_contest_advance_05_en", "p_contest_advance_06_en" } },
                { "contest_champion", new[] { "dj_contest_champion_01_en", "dj_contest_champion_02_en" } },
                { "contest_runnerup", new[] { "dj_contest_champion_03_en", "dj_contest_champion_04_en" } },
                { "rack_clear", new[] { "dj_rack_clear_01_en", "dj_rack_clear_02_en", "dj_rack_clear_03_en", "dj_rack_clear_04_en" } },
                { "rack_fail", new[] { "p_rack_fail_01_en", "p_rack_fail_02_en", "p_rack_fail_03_en", "p_rack_fail_04_en" } },
                { "speed100_25", new[] { "p_speed100_25_01_en", "p_speed100_25_02_en" } },
                { "speed100_50", new[] { "p_speed100_50_01_en", "p_speed100_50_02_en" } },
                { "speed100_75", new[] { "p_speed100_75_01_en", "p_speed100_75_02_en" } },
                { "speed100_90", new[] { "p_speed100_90_01_en", "p_speed100_90_02_en" } },
                { "speed100_finish_record", new[] { "dj_speed100_finish_01_en" } },
                { "speed100_finish_board", new[] { "dj_speed100_finish_02_en" } },
                { "speed100_finish", new[] { "dj_speed100_finish_03_en", "dj_speed100_finish_04_en" } },
                { "speed100_finish_close", new[] { "dj_speed100_finish_05_en" } },
                { "final_shot", new[] { "dj_final_shot_01_en", "dj_final_shot_02_en", "dj_final_shot_03_en", "dj_final_shot_04_en", "dj_final_shot_05_en" } },
                { "pose_ready", new[] { "p_pose_ready_01_en", "p_pose_ready_02_en", "p_pose_ready_03_en" } },
                { "pose_lost", new[] { "p_pose_lost_01_en", "p_pose_lost_02_en", "p_pose_lost_03_en" } },
                { "lastshot_make", new[] { "dj_lastshot_make_l01_en", "dj_lastshot_make_l02_en", "dj_lastshot_make_s01_en", "dj_lastshot_make_s02_en", "dj_lastshot_make_s03_en" } },
                { "lastshot_miss", new[] { "dj_lastshot_miss_l01_en", "dj_lastshot_miss_s01_en", "dj_lastshot_miss_s02_en", "dj_lastshot_miss_s03_en" } },
                { "lastshot_timeout", new[] { "dj_lastshot_timeout_s01_en", "dj_lastshot_timeout_l01_en" } },
                { "lastshot_overtime", new[] { "dj_lastshot_ot_l01_en", "dj_lastshot_ot_s01_en" } },
                { "lastshot_freethrow", new[] { "p_lastshot_ft_s01_en" } },
                { "lastshot_andone", new[] { "dj_lastshot_andone_s01_en" } },
                { "lastshot_foul_whistle", new[] { "ref_foul_whistle_01" } },
                { "lastshot_commentary_finals", new[] { "dj_lastshot_finals_l01_en", "dj_lastshot_finals_s01_en", "dj_lastshot_finals_s02_en" } },
                { "lastshot_commentary_g7", new[] { "dj_lastshot_g7_l01_en", "dj_lastshot_g7_s01_en", "dj_lastshot_g7_s02_en" } },
                { "lastshot_commentary_corner", new[] { "dj_lastshot_corner_l01_en", "dj_lastshot_corner_s01_en", "dj_lastshot_corner_s02_en" } },
                { "lastshot_result_make", new[] { "dj_lastshot_make_s02_en", "dj_lastshot_make_s03_en" } },
                { "lastshot_result_miss", new[] { "dj_lastshot_miss_s01_en", "dj_lastshot_miss_s03_en" } }
            };

        // Web audio.js PREGAME_COUNTDOWN_CLIPS (6).
        private static readonly string[] PregameCountdownClips =
        {
            "pre_countdown_street_03", "pre_countdown_street_04", "pre_countdown_street_07",
            "pre_countdown_wild_05", "pre_countdown_wild_06", "pre_countdown_wild_08"
        };

        // Web audio.js VOICE_CLIPS fixed lines, keyed by friendly id (Chinese text
        // omitted here; the clip files are the English VO lines).
        private static readonly Dictionary<string, string[]> FixedLines =
            new Dictionary<string, string[]>
            {
                { "money_ball", new[] { "dj_02_en" } },
                { "deep_three", new[] { "dj_03_en" } },
                { "hot_hand", new[] { "dj_04_en" } },
                { "halfcourt_chance", new[] { "dj_05_en" } },
                { "break_100", new[] { "dj_07_en" } },
                { "new_king", new[] { "dj_08_en" } },
                { "overtake_lead", new[] { "p_01_en", "p_02_en" } },
                { "final_10_seconds", new[] { "p_03_en" } },
                { "time_up", new[] { "p_04_en" } },
                { "percent_battle_start", new[] { "p_05_en" } },
                { "advance_finals", new[] { "p_06_en" } },
                { "sudden_death", new[] { "p_07_en" } },
                { "runner_up", new[] { "p_08_en" } },
                { "final_rush", new[] { "p_10_en" } },
                { "rack_rush_complete", new[] { "p_12_en" } },
                { "rival_pregame", new[] { "r_pre_01", "r_pre_02", "r_pre_03", "r_pre_04", "r_pre_05", "r_pre_06" } },
                { "rival_reaction", new[] { "r_ot_01", "r_ot_02", "r_ot_03", "r_ot_04", "r_ot_05" } },
                { "contest_taunt", new[] { "dj_c_01", "dj_c_02", "dj_c_03", "dj_c_04", "dj_c_05", "dj_c_06" } },
                { "money_rack_call", new[] { "dj_mk5_02_en" } },
                { "streak_call", new[] { "dj_ms5_05_en" } },
                { "make_call", new[] { "p_mk5_04_en", "p_mk8_02_en" } },
                { "rival_make", new[] { "r_mk8_03" } },
                { "rival_miss", new[] { "r_ms8_01" } },
                { "rival_taunt", new[] { "r_t_05" } }
            };

        // Web court-audio.js beds per venue (levels() with clear day, no rain).
        // FlowerCourt wind .14 / birds .36; WalkingCastle wind .56 / walk .42 /
        // steam .18 / pasture .34; Rainforest day .64 (night .74); MedCliff surf .54;
        // Lunar moon-suit .34 / static .28 (suppressed by Unity vacuum profile, see
        // SetVenueAmbience); RainyCourt rain loop .19; Beach ocean .17; coast gull .26.
        private static readonly Dictionary<VenuePresetKind, KeyValuePair<string, float>[]> VenueBeds =
            new Dictionary<VenuePresetKind, KeyValuePair<string, float>[]>
            {
                { VenuePresetKind.FlowerCourt, new[] { new KeyValuePair<string, float>("meadow-wind", 0.14f), new KeyValuePair<string, float>("meadow-birds", 0.36f) } },
                { VenuePresetKind.WalkingCastle, new[] { new KeyValuePair<string, float>("castle-wind", 0.56f), new KeyValuePair<string, float>("castle-walk", 0.42f), new KeyValuePair<string, float>("castle-steam", 0.18f), new KeyValuePair<string, float>("castle-pasture", 0.34f) } },
                { VenuePresetKind.Rainforest, new[] { new KeyValuePair<string, float>("forest-day", 0.64f) } },
                { VenuePresetKind.MedCliff, new[] { new KeyValuePair<string, float>("coast-surf", 0.54f), new KeyValuePair<string, float>("gull-call", 0.26f) } },
                { VenuePresetKind.ShonanCoast, new[] { new KeyValuePair<string, float>("coast-surf", 0.54f), new KeyValuePair<string, float>("gull-call", 0.26f) } },
                { VenuePresetKind.BeachSunset, new[] { new KeyValuePair<string, float>("coast-surf", 0.54f), new KeyValuePair<string, float>("ocean-waves-loop", 0.17f), new KeyValuePair<string, float>("gull-call", 0.26f) } },
                { VenuePresetKind.RainyCourt, new[] { new KeyValuePair<string, float>("rain-light-loop", 0.19f) } },
                { VenuePresetKind.LunarCrater, new[] { new KeyValuePair<string, float>("moon-suit", 0.34f), new KeyValuePair<string, float>("lunar-space-static", 0.28f) } }
            };

        // Web court-audio.js courts{} foot/ball per venue: [clip, volume, lowpassHz, speed].
        private struct CourtSurface
        {
            public string FootClip;
            public string BallClip;
            public float FootVolume;
            public float BallVolume;
            public int FootCutoffHz;
            public int BallCutoffHz;
        }

        private static CourtSurface SurfaceFor(VenuePresetKind venue)
        {
            switch (venue)
            {
                case VenuePresetKind.FlowerCourt:
                    return new CourtSurface { FootClip = "foot-grass", BallClip = "ball-soft", FootVolume = 0.46f, BallVolume = 0.63f, FootCutoffHz = 3600, BallCutoffHz = 1150 };
                case VenuePresetKind.WalkingCastle:
                    return new CourtSurface { FootClip = "foot-wood", BallClip = "ball-hard", FootVolume = 0.46f, BallVolume = 0.62f, FootCutoffHz = 5700, BallCutoffHz = 3100 };
                case VenuePresetKind.LunarCrater:
                    return new CourtSurface { FootClip = "foot-moon", BallClip = "ball-moon-dust", FootVolume = 0.52f, BallVolume = 0.46f, FootCutoffHz = 1450, BallCutoffHz = 580 };
                case VenuePresetKind.ChristmasEve:
                    return new CourtSurface { FootClip = "foot-moon", BallClip = "ball-soft", FootVolume = 0.42f, BallVolume = 0.58f, FootCutoffHz = 2750, BallCutoffHz = 2050 };
                case VenuePresetKind.Rainforest:
                    return new CourtSurface { FootClip = "foot-forest", BallClip = "ball-soft", FootVolume = 0.46f, BallVolume = 0.57f, FootCutoffHz = 4350, BallCutoffHz = 1900 };
                case VenuePresetKind.MedCliff:
                    return new CourtSurface { FootClip = "foot-asphalt", BallClip = "ball-hard", FootVolume = 0.56f, BallVolume = 0.78f, FootCutoffHz = 5400, BallCutoffHz = 5650 };
                default:
                    // Indoor / Theater90s / street / arctic / beach: wood foot, hard ball.
                    return new CourtSurface { FootClip = "foot-wood", BallClip = "ball-hard", FootVolume = 0.45f, BallVolume = 0.62f, FootCutoffHz = 6200, BallCutoffHz = 3100 };
            }
        }

        // ------------------------------------------------------------------
        // Lifecycle.
        // ------------------------------------------------------------------

        private void Awake()
        {
            bool silentLaunch = HasSilentLaunchFlag();
            IsMuted = Application.isBatchMode || silentLaunch || PlayerPrefs.GetInt(MutePrefKey, 0) != 0;
            if (silentLaunch)
            {
                AudioListener.volume = 0f;
            }

            sfxSource = CreateSource("AiBA_V3_SFX", false, 0.9f);
            voiceSource = CreateSource("AiBA_V3_Voice", false, 0.95f);
            crowdCheerSource = CreateSource("AiBA_V3_CrowdCheer", true, 0.0f);
            for (int i = 0; i < 3; i++)
            {
                var cue = CreateSource("AiBA_V3_Cue" + i, false, 0.9f);
                cue.gameObject.AddComponent<AudioLowPassFilter>();
                cueSources.Add(cue);
            }

            // AudioListener is owned by TrainingGymAudioHaptics (NIGHT-01). Never
            // create a second one here; only warn so a silent scene is diagnosable.
            if (!Application.isBatchMode)
            {
                var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                bool hasEnabled = false;
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (listeners[i] != null && listeners[i].enabled && listeners[i].gameObject.activeInHierarchy)
                    {
                        hasEnabled = true;
                        break;
                    }
                }
                if (!hasEnabled) Debug.LogWarning("[AiBA-AudioV3] no enabled AudioListener in scene; TrainingGymAudioHaptics should have added one.");
            }

            ApplyMuteState();
        }

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            venueManager = FindFirstObjectByType<VenuePresetManager>();
            if (prewarmOnStart) Prewarm();
            SyncVenue(force: true);
            TrySubscribe();
        }

        private void OnEnable() => TrySubscribe();

        private void OnDisable()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.SnapshotPublished -= HandleSnapshot;
                liveDriver.Session.NoticePublished -= HandleNotice;
                subscribed = false;
            }
        }

        private void Update()
        {
            SyncVenue(force: false);

            // Mute is owned by the TrainingGymAudioHaptics toggle (same PlayerPrefs
            // key); poll cheaply until Codex wires a direct call (see REPORT).
            mutePollTimer += Time.unscaledDeltaTime;
            if (mutePollTimer >= 1f)
            {
                mutePollTimer = 0f;
                bool muted = Application.isBatchMode || HasSilentLaunchFlag() || PlayerPrefs.GetInt(MutePrefKey, 0) != 0;
                if (muted != IsMuted) SetMuted(muted);
            }

            float pauseMul = pauseDuck ? PauseDuckLevel : 1f;
            float voiceMul = Time.time < voiceDuckUntil ? voiceDuckDepth : 1f;
            float duckMul = IsMuted ? 0f : pauseMul * voiceMul;

            // Bed crossfades (web syncLoops tau .36) with duck applied on top.
            float bedTau = BedFadeSeconds;
            foreach (var pair in bedSources)
            {
                string clipName = pair.Key;
                AudioSource src = pair.Value;
                float target = 0f;
                if (bedTargets.TryGetValue(clipName, out float level)) target = level * duckMul;
                src.volume = Approach(src.volume, target, bedTau);
                if (target <= 0f && src.volume < 0.005f && src.isPlaying) src.Stop();
                else if (target > 0f && !src.isPlaying) src.Play();
            }

            // Arena cheer bed (web crowdCheer .075 base, x(1+heat*1.5), final run .19).
            float cheerBase = finalRun ? 0.19f : 0.075f;
            float cheerTarget = (lastVenueId == VenuePresetKind.Indoor || lastVenueId == VenuePresetKind.Theater90s)
                ? cheerBase * (1f + crowdHeat * 1.5f) * duckMul
                : 0f;
            crowdCheerSource.volume = Approach(crowdCheerSource.volume, cheerTarget, PauseDuckRampSeconds);
            if (cheerTarget <= 0f && crowdCheerSource.volume < 0.005f && crowdCheerSource.isPlaying) crowdCheerSource.Stop();
            else if (cheerTarget > 0f && !crowdCheerSource.isPlaying) crowdCheerSource.Play();
        }

        // ------------------------------------------------------------------
        // Public API.
        // ------------------------------------------------------------------

        /// <summary>
        /// Canonical shot feedback. Web: AIBAHoopAudio.trigger(kind, impulse) with
        /// sample fallback (hoop-audio.js:358-375) + sSwish/sClank/sRimMake/sBoard.
        /// Chain venues (VenueAudioProfile.UsesChainNetSfx) get chain-swish /
        /// chain-rim-make / chain-clank; soft venues get swish / rim-make / clank.
        /// </summary>
        public void PlayShotFeedback(ShotFeedbackKind kind, bool made, float impulse01, VenuePresetKind venue)
        {
            if (IsMuted) return;
            bool chain = VenueAudioProfile.ForVenue(venue).UsesChainNetSfx;
            float gain = Mathf.Clamp(0.3f + impulse01 * 1.0f, 0.3f, 1.3f);
            switch (kind)
            {
                case ShotFeedbackKind.Net:
                    if (chain) PlayVariant("swish", new[] { "chain-swish-01", "chain-swish-02" }, 0.96f * gain);
                    else PlayVariant("swish", new[] { "swish-01", "swish-02", "swish-03" }, 0.92f * gain);
                    break;
                case ShotFeedbackKind.RimMake:
                    if (chain) PlayOneShot("chain-rim-make", 0.94f * gain);
                    else PlayOneShot("rim-make-01", 0.90f * gain);
                    break;
                case ShotFeedbackKind.Rim:
                    if (chain) PlayVariant("clank", new[] { "chain-rim-clank-01", "chain-rim-clank-02" }, 0.90f * gain);
                    else PlayVariant("clank", new[] { "rim-miss-01", "rim-miss-02" }, 0.86f * gain);
                    break;
                case ShotFeedbackKind.Board:
                    PlayVariant("board", new[] { "nba-board-01", "nba-board-02", "nba-board-03" }, 0.92f * gain);
                    break;
                case ShotFeedbackKind.Bounce:
                    PlayVariant("bounce", new[] { "bounce-indoor-01", "bounce-indoor-02" }, 0.72f * gain);
                    break;
            }
            // Web madeShotSound also layers the rim sample under a made rim shot;
            // made + Net already covers the swish case. See REPORT for the 4-tier
            // madeShotSound mapping (shots.js:570-594) not yet ported.
            if (made && kind == ShotFeedbackKind.RimMake) PlayOneShot("nba-rim-make", 0.94f * gain);
        }

        public void PlayShotFeedback(ShotFeedbackKind kind, bool made, float impulse01)
        {
            PlayShotFeedback(kind, made, impulse01, CurrentVenue());
        }

        /// <summary>
        /// Driver call with the clean-swish flag RackRushNotice does not carry.
        /// Takes precedence over the notice path for 250ms (see HandleNotice).
        /// </summary>
        public void NotifyShotResolved(bool made, bool cleanSwish, float impulse01)
        {
            lastDriverShotTime = Time.time;
            if (!takeOverShotFeedback) return;
            if (made) PlayShotFeedback(cleanSwish ? ShotFeedbackKind.Net : ShotFeedbackKind.RimMake, true, impulse01);
            else PlayShotFeedback(ShotFeedbackKind.Rim, false, impulse01);
        }

        /// <summary>Enable/disable the takeover subscription at runtime.</summary>
        public void SetTakeOverShotFeedback(bool takeOver)
        {
            takeOverShotFeedback = takeOver;
            if (takeOver) TrySubscribe();
            else OnDisable();
        }

        /// <summary>
        /// Venue ambience beds (web court-audio.js beds + syncSceneAmbience).
        /// LunarCrater follows the Unity profile: vacuum suppresses beds even
        /// though Web plays moon-suit / lunar-space-static there.
        /// </summary>
        public void SetVenueAmbience(VenuePresetKind venue, bool immediate = false)
        {
            lastVenueId = venue;
            foreach (string key in new List<string>(bedTargets.Keys)) bedTargets[key] = 0f;

            var profile = VenueAudioProfile.ForVenue(venue);
            if (!profile.SuppressAmbientInVacuum && VenueBeds.TryGetValue(venue, out var beds))
            {
                foreach (var bed in beds)
                {
                    bedTargets[bed.Key] = bed.Value;
                    EnsureBedSource(bed.Key);
                }
            }
            if (venue == VenuePresetKind.Rainforest)
            {
                // Web levels(): forest-day .64*(1-night), forest-night .74*night.
                bedTargets["forest-day"] = rainforestNight ? 0f : 0.64f;
                bedTargets["forest-night"] = rainforestNight ? 0.74f : 0f;
                EnsureBedSource("forest-day");
                EnsureBedSource("forest-night");
            }
            if (immediate)
            {
                foreach (var pair in bedSources)
                {
                    float target = bedTargets.TryGetValue(pair.Key, out float level) ? level : 0f;
                    pair.Value.volume = target;
                    if (target > 0f && !pair.Value.isPlaying) pair.Value.Play();
                    else if (target <= 0f && pair.Value.isPlaying) pair.Value.Stop();
                }
            }
        }

        public void SetRainforestNight(bool night)
        {
            if (rainforestNight == night) return;
            rainforestNight = night;
            if (lastVenueId == VenuePresetKind.Rainforest) SetVenueAmbience(lastVenueId);
        }

        /// <summary>
        /// Commentary event pool (web playAudioEvent). Picks a random clip from the
        /// event pool. PA/DJ roles are blocked outside arena voice space, exactly
        /// like Web (playAudioEvent roleGuess gate on sceneVoiceSpace()).
        /// Returns false when blocked or the pool/clip is missing.
        /// </summary>
        public bool PlayCommentary(string eventId)
        {
            return PlayCommentary(eventId, CommentaryRole.Auto);
        }

        public bool PlayCommentary(string eventId, CommentaryRole role)
        {
            if (IsMuted) return false;
            if (!CommentaryPools.TryGetValue(eventId, out string[] pool) || pool.Length == 0) return false;
            string clipName = pool[UnityEngine.Random.Range(0, pool.Length)];
            CommentaryRole resolved = role == CommentaryRole.Auto ? RoleForClip(clipName) : role;
            if ((resolved == CommentaryRole.Pa || resolved == CommentaryRole.Dj) && VoiceSpaceFor(CurrentVenue()) != VoiceSpace.Arena) return false;
            return PlayVoiceClip(clipName, resolved);
        }

        /// <summary>Fixed VOICE_CLIPS line by friendly id (e.g. "money_ball", "hot_hand").</summary>
        public bool PlayFixedLine(string lineId)
        {
            if (IsMuted) return false;
            if (!FixedLines.TryGetValue(lineId, out string[] pool) || pool.Length == 0) return false;
            string clipName = pool[UnityEngine.Random.Range(0, pool.Length)];
            return PlayVoiceClip(clipName, RoleForClip(clipName));
        }

        /// <summary>Direct voice clip by Resources base name (no extension).</summary>
        public bool PlayVoiceClip(string clipBaseName, CommentaryRole role)
        {
            if (IsMuted) return false;
            AudioClip clip = LoadClip(clipBaseName);
            if (clip == null || voiceSource == null) return false;
            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.Play();
            // Web voiceDuckForRole: pa 2300ms/.56, dj 2100ms/.58, player 1450ms/.72.
            float ms = 2300f;
            float depth = 0.56f;
            if (role == CommentaryRole.Dj) { ms = 2100f; depth = 0.58f; }
            else if (role == CommentaryRole.Player) { ms = 1450f; depth = 0.72f; }
            voiceDuckDepth = depth;
            voiceDuckUntil = Time.time + ms / 1000f + clip.length;
            return true;
        }

        /// <summary>Web PREGAME_COUNTDOWN_CLIPS: one random countdown line.</summary>
        public bool PlayPregameCountdown()
        {
            if (IsMuted) return false;
            string clipName = PregameCountdownClips[UnityEngine.Random.Range(0, PregameCountdownClips.Length)];
            return PlayVoiceClip(clipName, CommentaryRole.Player);
        }

        /// <summary>
        /// Court cue (web AIBACourtAudio.cue): foot / ball / catch / pickup /
        /// release / effort / land / pant / exclaim, with per-venue surface,
        /// 3-take slots, lowpass cutoff and stereo pan. Web slot lengths:
        /// foot/ball .5s, player-exclaim 2s, sideline 2s.
        /// </summary>
        public void PlayCourtCue(CourtCueKind kind, float amount = 1f, Vector3? worldPos = null)
        {
            if (IsMuted) return;
            CourtSurface surface = SurfaceFor(CurrentVenue());
            bool lunar = CurrentVenue() == VenuePresetKind.LunarCrater;
            switch (kind)
            {
                case CourtCueKind.Foot:
                    PlaySlot(surface.FootClip, 0.5f, surface.FootVolume * amount, 1f, surface.FootCutoffHz, worldPos);
                    break;
                case CourtCueKind.Ball:
                    PlaySlot(surface.BallClip, 0.5f, surface.BallVolume * amount, 1f, surface.BallCutoffHz, worldPos);
                    break;
                case CourtCueKind.Catch:
                    PlaySlot("ball-hand", 0.5f, 0.62f * amount, 1.03f, lunar ? 1200 : 3300, worldPos);
                    break;
                case CourtCueKind.Pickup:
                    PlaySlot("ball-hand", 0.5f, 0.39f * amount, 1.0f, lunar ? 1200 : 2650, worldPos);
                    break;
                case CourtCueKind.Release:
                    PlaySlot("ball-hand", 0.5f, 0.29f * amount, 1.2f, lunar ? 1200 : 3850, worldPos);
                    break;
                case CourtCueKind.Effort:
                    PlaySlot("player-effort", 0.8f, 0.56f * amount, 1f, lunar ? 2150 : 6300, null);
                    break;
                case CourtCueKind.Land:
                    PlaySlot("player-land", 0.5f, 0.54f * amount, 1f, lunar ? 1600 : 5400, worldPos);
                    break;
                case CourtCueKind.Pant:
                    PlaySlot("player-pant", 0.8f, 0.44f * amount, 1f, lunar ? 2200 : 5800, null);
                    break;
                case CourtCueKind.ExclaimMake:
                    PlaySlot("player-exclaim-make", 2f, 0.52f * amount, 1f, lunar ? 2100 : 6400, null);
                    break;
                case CourtCueKind.ExclaimMiss:
                    PlaySlot("player-exclaim-miss", 2f, 0.48f * amount, 1f, lunar ? 2100 : 6400, null);
                    break;
                case CourtCueKind.Crowd:
                    PlayCourtCrowd(amount, worldPos);
                    break;
            }
        }

        /// <summary>Web crowdFinalMake / crowdFinalMiss (finals only).</summary>
        public void PlayFinalCrowd(bool made)
        {
            if (IsMuted) return;
            PlayOneShot(made ? "crowd_final_make_01" : "crowd_final_miss_01", 0.88f);
        }

        /// <summary>Web christmasBells one-shot (brass bells, ChristmasEve).</summary>
        public void PlayChristmasBells(float strength = 1f)
        {
            if (IsMuted) return;
            PlayOneShot("christmas-brass-bells", 0.6f * Mathf.Clamp01(strength));
        }

        /// <summary>
        /// Pause duck, web setPauseAudioDuck: music/arena buses x0.45 with a .14s
        /// ramp, never a hard stop ("only the gameplay clock stops, the show
        /// layer stays alive"). Applies to ambience beds + cheer bed here.
        /// </summary>
        public void SetPausedDuck(bool paused)
        {
            pauseDuck = paused;
        }

        /// <summary>Web setCrowdHeat: crowd level rises with streak heat.</summary>
        public void SetCrowdHeat(float level)
        {
            crowdHeat = Mathf.Clamp01(level);
        }

        public void SetFinalRun(bool finalRun)
        {
            this.finalRun = finalRun;
        }

        private static bool HasSilentLaunchFlag()
        {
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("SIMULATOR_UDID")))
                return true;
            try
            {
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "-aibaSilent" || args[i] == "--silent")
                        return true;
                }
            }
            catch (System.Exception)
            {
                // Ignore command line access restriction on sandboxed mobile targets.
            }
            return false;
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            if (!Application.isBatchMode)
            {
                PlayerPrefs.SetInt(MutePrefKey, muted ? 1 : 0);
                PlayerPrefs.Save();
            }
            ApplyMuteState();
        }

        /// <summary>Load the shot-feedback clips + current venue beds up front.</summary>
        public void Prewarm()
        {
            string[] core =
            {
                "chain-swish-01", "chain-swish-02", "chain-rim-make", "chain-rim-clank-01", "chain-rim-clank-02",
                "swish-01", "swish-02", "swish-03", "rim-make-01", "rim-miss-01", "rim-miss-02",
                "nba-rim-01", "nba-rim-02", "nba-rim-make", "nba-board-01", "nba-board-02", "nba-board-03",
                "bounce-indoor-01", "bounce-indoor-02", "bounce-sequence-indoor-01"
            };
            foreach (string name in core) LoadClip(name);
            SetVenueAmbience(CurrentVenue());
        }

        // ------------------------------------------------------------------
        // Session wiring (takeover only; default off, see header).
        // ------------------------------------------------------------------

        private void TrySubscribe()
        {
            if (!takeOverShotFeedback || subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.SnapshotPublished += HandleSnapshot;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            // Shot timing / heat hooks live here once the driver calls
            // NotifyShotResolved; nothing to play per snapshot in v3.
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (!takeOverShotFeedback) return;
            switch (notice.kind)
            {
                case RackRushEvent.BallReleased:
                    PlayCourtCue(CourtCueKind.Release);
                    break;
                case RackRushEvent.BallReady:
                    PlayShotFeedback(ShotFeedbackKind.Bounce, false, 0.5f);
                    break;
                case RackRushEvent.ShotResolved:
                    // Driver call wins for 250ms (it carries the clean-swish flag).
                    if (Time.time - lastDriverShotTime < 0.25f) break;
                    if (notice.made) PlayShotFeedback(ShotFeedbackKind.Net, true, 0.8f);
                    else PlayShotFeedback(ShotFeedbackKind.Rim, false, 0.8f);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Helpers.
        // ------------------------------------------------------------------

        private VenuePresetKind CurrentVenue()
        {
            if (venueManager != null) return venueManager.ActiveVenue;
            return lastVenueId;
        }

        private void SyncVenue(bool force)
        {
            if (venueManager == null) return;
            if (!force && venueManager.ActiveVenue == lastVenueId) return;
            SetVenueAmbience(venueManager.ActiveVenue);
        }

        private static VoiceSpace VoiceSpaceFor(VenuePresetKind venue)
        {
            // Web AIBACourtAudio.voice(): indoor -> arena; flowerCourt /
            // walkingCastle / medCliff / christmasEve -> open; rainforest ->
            // forest; lunarCrater -> radio.
            switch (venue)
            {
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                    return VoiceSpace.Arena;
                case VenuePresetKind.Rainforest:
                    return VoiceSpace.Forest;
                case VenuePresetKind.LunarCrater:
                    return VoiceSpace.Radio;
                default:
                    return VoiceSpace.Open;
            }
        }

        private static CommentaryRole RoleForClip(string clipBaseName)
        {
            if (clipBaseName.StartsWith("dj_", StringComparison.Ordinal)) return CommentaryRole.Dj;
            if (clipBaseName.StartsWith("r_", StringComparison.Ordinal)) return CommentaryRole.Player;
            return CommentaryRole.Pa;
        }

        private AudioClip LoadClip(string clipBaseName)
        {
            if (clipCache.TryGetValue(clipBaseName, out AudioClip cached)) return cached;
            AudioClip clip = Resources.Load<AudioClip>(ResourceRoot + clipBaseName);
            if (clip == null)
            {
                if (missingClips.Add(clipBaseName)) Debug.LogWarning($"[AiBA-AudioV3] missing clip: {ResourceRoot}{clipBaseName}");
                return null;
            }
            clipCache[clipBaseName] = clip;
            LoadedClipCount++;
            return clip;
        }

        private void PlayOneShot(string clipBaseName, float volume)
        {
            if (IsMuted) return;
            AudioClip clip = LoadClip(clipBaseName);
            if (clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>Web extPlayVariant: random pick, never the same key twice in a row.</summary>
        private void PlayVariant(string group, string[] clipBaseNames, float volume)
        {
            if (IsMuted || clipBaseNames == null || clipBaseNames.Length == 0) return;
            lastVariant.TryGetValue(group, out string last);
            var choices = new List<string>(clipBaseNames.Length);
            foreach (string name in clipBaseNames)
            {
                if (name != last) choices.Add(name);
            }
            if (choices.Count == 0) choices.AddRange(clipBaseNames);
            string pick = choices[UnityEngine.Random.Range(0, choices.Count)];
            lastVariant[group] = pick;
            PlayOneShot(pick, volume);
        }

        /// <summary>
        /// Web court-audio play(): the mp3 holds 3 equal-length takes; play one
        /// slot (take index round-robins, never the same twice in a row).
        /// </summary>
        private void PlaySlot(string clipBaseName, float slotSeconds, float volume, float speed, int cutoffHz, Vector3? worldPos)
        {
            if (IsMuted) return;
            AudioClip clip = LoadClip(clipBaseName);
            if (clip == null || cueSources.Count == 0) return;
            AudioSource src = cueSources[cueRoundRobin % cueSources.Count];
            cueRoundRobin++;

            int take = 0;
            string group = "slot_" + clipBaseName;
            if (lastVariant.TryGetValue(group, out string lastTake) && int.TryParse(lastTake, out int parsed)) take = (parsed + 1 + UnityEngine.Random.Range(0, 2)) % 3;
            else take = UnityEngine.Random.Range(0, 3);
            lastVariant[group] = take.ToString();

            float pan = 0f;
            float gain = 1f;
            if (worldPos.HasValue && Camera.main != null)
            {
                Vector3 toEvent = worldPos.Value - Camera.main.transform.position;
                float distance = toEvent.magnitude;
                Vector3 right = Camera.main.transform.right;
                pan = Mathf.Clamp(Vector3.Dot(toEvent.normalized, right) * Mathf.Min(1f, distance / 5f), -0.75f, 0.75f);
                gain = 1f / (1f + Mathf.Max(0f, distance - 3f) * 0.04f);
            }

            var filter = src.GetComponent<AudioLowPassFilter>();
            if (filter != null) filter.cutoffFrequency = cutoffHz;
            src.panStereo = pan;
            src.pitch = speed * (0.92f + UnityEngine.Random.value * 0.16f);
            src.clip = clip;
            src.time = Mathf.Min(take * slotSeconds, Mathf.Max(0f, clip.length - 0.05f));
            src.volume = Mathf.Clamp01(volume * gain);
            src.Play();
            StartCoroutine(StopSlotAfter(src, clip, slotSeconds + 0.05f));
        }

        private IEnumerator StopSlotAfter(AudioSource source, AudioClip clip, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (source != null && source.clip == clip && source.isPlaying) source.Stop();
        }

        private void PlayCourtCrowd(float amount, Vector3? worldPos)
        {
            // Web courts{} crowd per venue; flowerCourt / medCliff fall back to
            // sideline-clap below .8 amount.
            VenuePresetKind venue = CurrentVenue();
            string clipName = "arena-fan-shout";
            float volume = 0.50f;
            int cutoff = 5600;
            switch (venue)
            {
                case VenuePresetKind.FlowerCourt:
                    clipName = amount < 0.8f ? "sideline-clap" : "sideline-rural-cheer";
                    volume = amount < 0.8f ? 0.35f : 0.34f;
                    cutoff = amount < 0.8f ? 2500 : 2400;
                    break;
                case VenuePresetKind.MedCliff:
                    clipName = amount < 0.8f ? "sideline-clap" : "sideline-cheer";
                    volume = amount < 0.8f ? 0.30f : 0.42f;
                    cutoff = amount < 0.8f ? 2900 : 3200;
                    break;
                case VenuePresetKind.Indoor:
                case VenuePresetKind.Theater90s:
                    clipName = "arena-fan-shout";
                    volume = 0.50f;
                    cutoff = 5600;
                    break;
                default:
                    return;
            }
            PlaySlot(clipName, 2f, volume * amount, 1f, cutoff, worldPos);
        }

        private void EnsureBedSource(string clipBaseName)
        {
            if (bedSources.ContainsKey(clipBaseName)) return;
            AudioClip clip = LoadClip(clipBaseName);
            if (clip == null) return;
            var src = CreateSource("AiBA_V3_Bed_" + clipBaseName, true, 0f);
            src.clip = clip;
            bedSources[clipBaseName] = src;
        }

        private void ApplyMuteState()
        {
            if (sfxSource != null) sfxSource.mute = IsMuted;
            if (voiceSource != null) voiceSource.mute = IsMuted;
            if (crowdCheerSource != null) crowdCheerSource.mute = IsMuted;
            foreach (var src in cueSources) if (src != null) src.mute = IsMuted;
            foreach (var pair in bedSources) if (pair.Value != null) pair.Value.mute = IsMuted;
        }

        private AudioSource CreateSource(string childName, bool loop, float volume)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = volume;
            src.spatialBlend = 0f;
            return src;
        }

        private static float Approach(float current, float target, float tauSeconds)
        {
            if (tauSeconds <= 0f) return target;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / tauSeconds);
            return Mathf.Lerp(current, target, k);
        }
    }
}
