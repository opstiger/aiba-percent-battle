using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// SYS-06 (Audio: BGM + Arena Ambience + Shot SFX) and SYS-07 (iOS Haptics)
    /// for TrainingGym / Indoor Arena, sourced from frozen web v2.49.16 assets/aiba-audio/.
    /// Automatically stays muted in batchmode / automated tests.
    /// </summary>
    public sealed class TrainingGymAudioHaptics : MonoBehaviour
    {
        private const string MutePrefKey = "aiba_ios_audio_muted";

        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetManager venueManager;
        private VenuePresetKind lastVenueId = VenuePresetKind.Indoor;
        private AudioSource bgmSource;
        private AudioSource ambienceSource;
        private AudioSource sfxSource;
        private float venueAmbienceVolume = 0.22f;
        private float venueSfxPitch = 1.0f;
        private float venueCheerGain = 0.55f;
        private bool suppressAmbientInVacuum;

        private AudioClip menuBgm;
        private AudioClip menuWhoosh;
        private AudioClip contestStartCue;
        private AiBAVenueAudioEngineV3 venueAudio;
        private bool rackClearAnnounced;
        private AudioClip crowdLoop;
        private AudioClip swish1;
        private AudioClip swish2;
        private AudioClip rimMiss;
        private AudioClip bounce;
        private AudioClip crowdCheer;
        private AudioClip crowdBoo;
        private AudioClip gameHorn;
        private AudioClip startWhistle;
        private AudioClip shoeSqueak;

        private RackRushSession subscribedSession;
        private bool silentLaunch;

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AibaActivatePlaybackAudio();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AibaHasSilentLaunchArgument();
#endif
        private bool wasInMenu = true;
        private long lastRunId;
        private bool sweetSpotPulsed;
        private int swishToggle;

        public bool IsMuted { get; private set; }
        public int LoadedClipCount { get; private set; }

        private void Awake()
        {
            silentLaunch = Application.isBatchMode || HasSilentLaunchFlag();
            IsMuted = silentLaunch || PlayerPrefs.GetInt(MutePrefKey, 0) != 0;
            EnsureAudioListener();
            if (silentLaunch) AudioListener.volume = 0f;

            bgmSource = CreateSource("AiBA_BGM", true, 0.28f);
            ambienceSource = CreateSource("AiBA_Ambience", true, 0.22f);
            sfxSource = CreateSource("AiBA_SFX", false, 0.85f);

            menuBgm = LoadClip("menu-basketball-dubstep");
            menuWhoosh = LoadClip("ui_mode_whoosh_01");
            contestStartCue = LoadClip("ui_start_game_01");
            crowdLoop = LoadClip("crowd-basketball-game");
            swish1 = LoadClip("swish-01");
            swish2 = LoadClip("swish-02");
            rimMiss = LoadClip("rim-miss-01");
            bounce = LoadClip("bounce-indoor-01");
            crowdCheer = LoadClip("crowd-cheer-indoor-01");
            crowdBoo = LoadClip("crowd-boo-01");
            gameHorn = LoadClip("game-horn-01");
            startWhistle = LoadClip("start-whistle-01");
            shoeSqueak = LoadClip("shoe-squeak-01");

            ApplyMuteState();
        }

        internal static bool HasSilentLaunchFlag()
        {
            try
            {
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "-aibaSilent" || args[i] == "--silent")
                        return true;
                }
            }
            catch { }
#if UNITY_IOS && !UNITY_EDITOR
            // iOS launch arguments from simctl / XCUITest are visible to NSProcessInfo,
            // not to Environment.GetCommandLineArgs().
            try
            {
                if (AibaHasSilentLaunchArgument() != 0)
                    return true;
            }
            catch { }
#endif
            return false;
        }

        private void EnsureAudioListener()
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
            if (!hasEnabled)
            {
                Camera mainCam = Camera.main;
                GameObject host = mainCam != null ? mainCam.gameObject : gameObject;
                var added = host.GetComponent<AudioListener>() ?? host.AddComponent<AudioListener>();
                added.enabled = true;
            }
            if (!IsMuted && !Application.isBatchMode)
            {
                AudioListener.pause = false;
                if (AudioListener.volume <= 0.01f) AudioListener.volume = 1f;
            }
            Debug.Log($"[AiBA-Audio] listeners={listeners.Length}, sampleRate={AudioSettings.outputSampleRate}, muted={IsMuted}, silentLaunch={silentLaunch}, listenerVol={AudioListener.volume:F2}, listenerPaused={AudioListener.pause}");
        }

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            venueManager = FindFirstObjectByType<VenuePresetManager>();
            TrySubscribe();
            SyncVenueAudioProfile(force: true);
            ActivatePlaybackAudio();
            UpdateMusicState();
        }

        private void OnEnable() => TrySubscribe();

        private void OnApplicationPause(bool paused)
        {
            if (!paused) ActivatePlaybackAudio();
        }

        private void ActivatePlaybackAudio()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (!silentLaunch && !IsMuted) AibaActivatePlaybackAudio();
#endif
        }

        private void OnDisable() => UnsubscribeFromSession();

        private void UnsubscribeFromSession()
        {
            if (subscribedSession == null) return;
            subscribedSession.SnapshotPublished -= HandleSnapshot;
            subscribedSession.NoticePublished -= HandleNotice;
            subscribedSession = null;
        }

        public void ToggleMute()
        {
            if (silentLaunch) return;
            IsMuted = !IsMuted;
            PlayerPrefs.SetInt(MutePrefKey, IsMuted ? 1 : 0);
            PlayerPrefs.Save();
            ActivatePlaybackAudio();
            ApplyMuteState();
            UpdateMusicState();
        }

        private void TrySubscribe()
        {
            var session = liveDriver != null ? liveDriver.Session : null;
            if (session == subscribedSession) return;
            UnsubscribeFromSession();
            if (session == null) return;
            session.SnapshotPublished += HandleSnapshot;
            session.NoticePublished += HandleNotice;
            subscribedSession = session;
        }

        private void Update()
        {
            TrySubscribe();
            SyncVenueAudioProfile(force: false);
            if (liveDriver == null) return;
            bool inMenu = liveDriver.IsInMenu;
            if (inMenu != wasInMenu)
            {
                wasInMenu = inMenu;
                UpdateMusicState();
                if (inMenu) PlayOneShot(menuWhoosh, 0.42f);
                else if (liveDriver.Session?.Mode == GameModeKind.ThreePointContest)
                    PlayOneShot(contestStartCue, 1f);
            }
        }

        private void SyncVenueAudioProfile(bool force)
        {
            if (venueManager == null) return;
            if (!force && venueManager.ActiveVenue == lastVenueId) return;
            lastVenueId = venueManager.ActiveVenue;

            var profile = VenueAudioProfile.ForVenue(lastVenueId);
            suppressAmbientInVacuum = profile.SuppressAmbientInVacuum;
            if (lastVenueId == VenuePresetKind.Theater90s)
            {
                // 90s retro broadcast arena: fuller packed-bowl crowd murmur, slightly warm analog pitch, bigger cheer
                venueAmbienceVolume = 0.34f;
                venueSfxPitch = 0.96f;
                venueCheerGain = 0.68f;
            }
            else if (suppressAmbientInVacuum)
            {
                venueAmbienceVolume = 0f;
                venueSfxPitch = 0.88f;
                venueCheerGain = 0.12f;
            }
            else
            {
                venueAmbienceVolume = Mathf.Clamp(profile.AmbientVolume, 0.08f, 0.38f);
                venueSfxPitch = profile.UsesChainNetSfx ? 1.05f : 1.0f;
                venueCheerGain = profile.Ambient == VenueAmbientKind.IndoorArena ? 0.58f : 0.42f;
            }

            if (ambienceSource != null)
            {
                ambienceSource.volume = venueAmbienceVolume;
                ambienceSource.pitch = lastVenueId == VenuePresetKind.Theater90s ? 0.97f : 1.0f;
                if (suppressAmbientInVacuum && ambienceSource.isPlaying) ambienceSource.Stop();
            }
            if (sfxSource != null)
            {
                sfxSource.pitch = venueSfxPitch;
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId && snapshot.runId > 0)
            {
                lastRunId = snapshot.runId;
                rackClearAnnounced = false;
                sweetSpotPulsed = false;
                PlayOneShot(startWhistle, 0.62f);
            }

            if (liveDriver != null && liveDriver.Session != null)
            {
                if (snapshot.phase == RackRushPhase.Charging)
                {
                    double charge = liveDriver.Session.Charge01;
                    if (!sweetSpotPulsed && charge >= 0.68 && charge <= 0.80)
                    {
                        sweetSpotPulsed = true;
                        TriggerHaptic(light: true);
                    }
                }
                else
                {
                    sweetSpotPulsed = false;
                }
            }
        }

        private void HandleNotice(RackRushNotice notice)
        {
            switch (notice.kind)
            {
                case RackRushEvent.BallReleased:
                    PlayOneShot(shoeSqueak, 0.28f);
                    TriggerHaptic(light: true);
                    break;

                case RackRushEvent.ShotResolved:
                    if (notice.made)
                    {
                        AudioClip swish = (swishToggle++ % 2 == 0 ? swish1 : swish2) ?? swish1;
                        PlayOneShot(swish, 0.90f);
                        PlayOneShot(crowdCheer, venueCheerGain);
                        TriggerHaptic(light: false);
                        var session = liveDriver?.Session;
                        if (!rackClearAnnounced && session?.Mode == GameModeKind.RackRushClassic &&
                            session.LevelTarget > 0 && session.LevelScore >= session.LevelTarget)
                        {
                            rackClearAnnounced = true;
                            PlayRackCommentary("rack_clear");
                        }
                    }
                    else
                    {
                        PlayOneShot(rimMiss, 0.78f);
                        PlayOneShot(crowdBoo, 0.26f);
                    }
                    break;

                case RackRushEvent.BallReady:
                    PlayOneShot(bounce, 0.22f);
                    break;

                case RackRushEvent.LevelEnded:
                    rackClearAnnounced = false;
                    break;

                case RackRushEvent.RunEnded:
                    if (liveDriver?.Session?.Mode == GameModeKind.RackRushClassic && !liveDriver.Session.Completed)
                        PlayRackCommentary("rack_fail");
                    PlayOneShot(gameHorn, 0.78f);
                    TriggerHaptic(light: false);
                    break;
            }
        }

        private void PlayRackCommentary(string eventId)
        {
            if (IsMuted) return;
            if (venueAudio == null) venueAudio = FindFirstObjectByType<AiBAVenueAudioEngineV3>();
            venueAudio?.PlayCommentary(eventId);
        }

        private void UpdateMusicState()
        {
            if (IsMuted)
            {
                if (bgmSource != null && bgmSource.isPlaying) bgmSource.Pause();
                if (ambienceSource != null && ambienceSource.isPlaying) ambienceSource.Pause();
                return;
            }

            bool inMenu = liveDriver == null || liveDriver.IsInMenu;
            if (inMenu)
            {
                if (ambienceSource != null && ambienceSource.isPlaying) ambienceSource.Stop();
                if (bgmSource != null && menuBgm != null && !bgmSource.isPlaying)
                {
                    bgmSource.clip = menuBgm;
                    bgmSource.Play();
                }
            }
            else
            {
                if (bgmSource != null && bgmSource.isPlaying) bgmSource.Stop();
                if (ambienceSource != null && crowdLoop != null && !ambienceSource.isPlaying)
                {
                    ambienceSource.clip = crowdLoop;
                    ambienceSource.Play();
                }
            }
        }

        private void ApplyMuteState()
        {
            if (bgmSource != null) bgmSource.mute = IsMuted;
            if (ambienceSource != null) ambienceSource.mute = IsMuted;
            if (sfxSource != null) sfxSource.mute = IsMuted;
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (IsMuted || clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, volume);
        }

        private static void TriggerHaptic(bool light)
        {
            if (Application.isBatchMode) return;
            // TT-11: the haptics engine owns all cues once it has taken over (mounted +
            // subscribed); without the engine this path is unchanged.
            if (AiBAIosHapticsEngine.IsTakeOverActive) return;
            IosHapticsBridge.Trigger(light ? HapticCueKind.SweetSpotTick : HapticCueKind.SwishSuccess);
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

        private AudioClip LoadClip(string clipName)
        {
            var clip = Resources.Load<AudioClip>("AiBA/Audio/" + clipName);
            if (clip != null) LoadedClipCount++;
            return clip;
        }
    }
}
