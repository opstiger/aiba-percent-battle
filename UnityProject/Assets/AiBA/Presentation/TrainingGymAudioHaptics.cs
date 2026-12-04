using AiBA.Bootstrap;
using AiBA.Contracts;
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
        private AudioSource bgmSource;
        private AudioSource ambienceSource;
        private AudioSource sfxSource;

        private AudioClip menuBgm;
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

        private bool subscribed;
        private bool wasInMenu = true;
        private long lastRunId;
        private bool sweetSpotPulsed;
        private int swishToggle;

        public bool IsMuted { get; private set; }
        public int LoadedClipCount { get; private set; }

        private void Awake()
        {
            IsMuted = Application.isBatchMode || PlayerPrefs.GetInt(MutePrefKey, 0) != 0;

            bgmSource = CreateSource("AiBA_BGM", true, 0.28f);
            ambienceSource = CreateSource("AiBA_Ambience", true, 0.22f);
            sfxSource = CreateSource("AiBA_SFX", false, 0.85f);

            menuBgm = LoadClip("menu-basketball-dubstep");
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

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            TrySubscribe();
            UpdateMusicState();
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

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            if (!Application.isBatchMode)
            {
                PlayerPrefs.SetInt(MutePrefKey, IsMuted ? 1 : 0);
                PlayerPrefs.Save();
            }
            ApplyMuteState();
            UpdateMusicState();
        }

        private void TrySubscribe()
        {
            if (subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.SnapshotPublished += HandleSnapshot;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        private void Update()
        {
            if (liveDriver == null) return;
            bool inMenu = liveDriver.IsInMenu;
            if (inMenu != wasInMenu)
            {
                wasInMenu = inMenu;
                UpdateMusicState();
                if (!inMenu) PlayOneShot(startWhistle, 0.65f);
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId && snapshot.runId > 0)
            {
                lastRunId = snapshot.runId;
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
                        PlayOneShot(crowdCheer, 0.55f);
                        TriggerHaptic(light: false);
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
                case RackRushEvent.RunEnded:
                    PlayOneShot(gameHorn, 0.78f);
                    TriggerHaptic(light: false);
                    break;
            }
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
#if UNITY_IOS && !UNITY_EDITOR
            if (!light) Handheld.Vibrate();
#endif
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
