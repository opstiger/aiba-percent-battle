using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace AiBA.Presentation
{
    /// <summary>
    /// U-MENU-01 · 1:1 port of Web src/ui/menu.js + src/ui/loading.js cover hero stack:
    /// pairs one static cover frame (Resources/AiBA/Covers/cover-*.png) with the matching
    /// muted looping video clip (StreamingAssets/AiBA/Videos/cover-*-lite.mp4), matches
    /// the 960x540 source aspect so no transparent letterbox strips bleed through, and fades
    /// cleanly from 0 -> 1 over 0.35s once VideoPlayer playback begins.
    /// </summary>
    public sealed class MenuCoverVideoPlayer : MonoBehaviour
    {
        public static readonly string[] CoverIds =
        {
            "cover-j23",
            "cover-k24",
            "cover-a03",
            "cover-t01",
            "cover-v15"
        };

        private const int SourceWidth = 960;
        private const int SourceHeight = 540;
        private const float FadeInSeconds = 0.35f;

        private VideoPlayer player;
        private RenderTexture targetRt;
        private bool hasClip;
        private bool isShowing;

        public string ActiveCoverId { get; private set; }
        public Texture2D StaticCoverTexture { get; private set; }
        public bool HasActiveVideo =>
            hasClip && isShowing && player != null && player.isPlaying && player.frame >= 0 && targetRt != null;
        public float VideoFadeAlpha { get; private set; }
        public Texture CurrentTexture => HasActiveVideo ? targetRt : null;

        private void Awake()
        {
            SelectAndLoadCover();
        }

        private void Update()
        {
            if (!isShowing)
            {
                VideoFadeAlpha = 0f;
                return;
            }

            if (HasActiveVideo)
            {
                VideoFadeAlpha = Mathf.MoveTowards(VideoFadeAlpha, 1f, Time.unscaledDeltaTime / FadeInSeconds);
            }
            else if (VideoFadeAlpha > 0f)
            {
                VideoFadeAlpha = 0f;
            }
        }

        public void SetMenuVisible(bool inMenu)
        {
            isShowing = inMenu;
            if (!inMenu)
                VideoFadeAlpha = 0f;
            if (!hasClip || player == null) return;
            if (inMenu)
            {
                if (!player.isPlaying) player.Play();
            }
            else
            {
                if (player.isPlaying) player.Pause();
            }
        }

        private void SelectAndLoadCover()
        {
            var availableIds = new System.Collections.Generic.List<string>(CoverIds.Length);
            string videoDir = Path.Combine(Application.streamingAssetsPath, "AiBA", "Videos");
            for (int i = 0; i < CoverIds.Length; i++)
            {
                string id = CoverIds[i];
                if (Resources.Load<Texture2D>("AiBA/Covers/" + id) != null ||
                    File.Exists(Path.Combine(videoDir, id + "-lite.mp4")))
                {
                    availableIds.Add(id);
                }
            }

            ActiveCoverId = availableIds.Count > 0
                ? availableIds[Random.Range(0, availableIds.Count)]
                : CoverIds[0];

            StaticCoverTexture = Resources.Load<Texture2D>("AiBA/Covers/" + ActiveCoverId);

            if (Application.isBatchMode) return;

            string clipPath = Path.Combine(videoDir, ActiveCoverId + "-lite.mp4");
            if (!File.Exists(clipPath)) return;

            targetRt = new RenderTexture(SourceWidth, SourceHeight, 0, RenderTextureFormat.ARGB32);
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.audioOutputMode = VideoAudioOutputMode.None; // Menu BGM owns audio
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = targetRt;
            player.url = "file://" + clipPath;
            player.Prepare();
            hasClip = true;
        }

        private void OnDestroy()
        {
            if (targetRt != null)
            {
                targetRt.Release();
                Destroy(targetRt);
            }
        }
    }
}
