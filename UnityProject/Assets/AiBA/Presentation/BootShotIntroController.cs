using System;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// 1:1 port of frozen Web src/ui/boot-shot.js (MARVIS-14 verified):
    /// - Exact 4-keyframe CINE camera glide (0.00 / 1.05 / 2.90 / 4.30s, FOV 71->71->69->66)
    /// - Saves and restores camera FOV on exit/skip/destroy (zero FOV leak into live gameplay)
    /// - Press-and-hold charge bar -> release (or 10s idle auto-fire) into guaranteed sweet-spot swish
    /// - Top-right "跳过" button anchored 12px inside Screen.safeArea (Web styles.css:898)
    /// - Uses flagship theater90s only when no custom venue is active; never overwrites user venue
    /// - Automatically bypassed in Application.isBatchMode so automated tests never block.
    /// </summary>
    public sealed class BootShotIntroController : MonoBehaviour
    {
        private const string SeenPrefKey = "aiba_boot_shot_seen";
        private const float CineDuration = 4.30f;
        private const float IdleAutoFireSeconds = 10.0f;
        private const float FlightDuration = 1.15f;
        private const float BlackHoldSeconds = 0.14f;
        private const float BlackFadeSeconds = 0.38f;

        private struct CineKeyframe
        {
            public float t;
            public Vector3 pos;
            public Vector3 look;
            public float fov;
        }

        // Exact Web src/ui/boot-shot.js:55-58 CINE keyframes
        private static readonly CineKeyframe[] CineFrames =
        {
            new CineKeyframe { t = 0.00f, pos = new Vector3(-0.25f, 0.60f, 3.45f), look = new Vector3(0f, 2.05f, -8f), fov = 71f },
            new CineKeyframe { t = 1.05f, pos = new Vector3(-0.18f, 0.68f, 3.38f), look = new Vector3(0f, 2.12f, -8f), fov = 71f },
            new CineKeyframe { t = 2.90f, pos = new Vector3( 0.10f, 0.98f, 3.02f), look = new Vector3(0f, 2.45f, -8f), fov = 69f },
            new CineKeyframe { t = 4.30f, pos = new Vector3( 0.55f, 1.30f, 2.68f), look = new Vector3(0f, 2.95f, -8f), fov = 66f }
        };

        public enum BootStage
        {
            Inactive = 0,
            CameraRise = 1,
            WaitingForTap = 2,
            Charging = 3,
            SwishFlight = 4,
            FadeOut = 5
        }

        public event Action OnBootShotSwish;
        public event Action OnBootIntroFinished;

        private BootStage stage = BootStage.Inactive;
        private float stageElapsed;
        private float charge01;
        private float curtainAlpha;
        private float savedFov = -1f;
        private bool hasSavedFov;
        private GameObject introBall;
        private Vector3 ballStartPos;
        private readonly Vector3 ballTargetPos = new Vector3(0f, 3.05f, -8.00f);
        private bool swishFired;

        public BootStage CurrentStage => stage;
        public bool IsRunning => stage != BootStage.Inactive;

        private void Start()
        {
            if (Application.isBatchMode) return;
            if (PlayerPrefs.GetInt(SeenPrefKey, 0) == 0)
                BeginBootIntro();
        }

        public void BeginBootIntro()
        {
            // Only switch to flagship theater90s if currently on default Indoor placeholder;
            // never overwrite a custom flagship venue the user already picked.
            var venueMgr = FindFirstObjectByType<VenuePresetManager>();
            if (venueMgr != null && venueMgr.ActiveVenue == VenuePresetKind.Indoor)
            {
                venueMgr.ApplyVenue(VenuePresetKind.Theater90s);
                var arena = FindFirstObjectByType<IndoorArenaAtmosphere>();
                if (arena != null) arena.SetTheaterMode(true);
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                savedFov = cam.fieldOfView;
                hasSavedFov = true;
            }

            stage = BootStage.CameraRise;
            stageElapsed = 0f;
            charge01 = 0f;
            curtainAlpha = 0f;
            swishFired = false;
        }

        public void SkipIntro()
        {
            PlayerPrefs.SetInt(SeenPrefKey, 1);
            PlayerPrefs.Save();
            RestoreCameraFov();
            CleanupBall();
            stage = BootStage.Inactive;
            curtainAlpha = 0f;
            OnBootIntroFinished?.Invoke();
        }

        private void RestoreCameraFov()
        {
            if (!hasSavedFov) return;
            Camera cam = Camera.main;
            if (cam != null && savedFov > 10f)
                cam.fieldOfView = savedFov;
            hasSavedFov = false;
        }

        private void Update()
        {
            if (stage == BootStage.Inactive) return;
            float dt = Time.unscaledDeltaTime;
            stageElapsed += dt;

            Camera cam = Camera.main;

            switch (stage)
            {
                case BootStage.CameraRise:
                    SampleCine(Mathf.Min(stageElapsed, CineDuration), out Vector3 cPos, out Vector3 cLook, out float cFov);
                    if (cam != null)
                    {
                        cam.transform.position = cPos;
                        cam.transform.LookAt(cLook, Vector3.up);
                        cam.fieldOfView = cFov;
                    }
                    if (stageElapsed >= CineDuration)
                    {
                        stage = BootStage.WaitingForTap;
                        stageElapsed = 0f;
                    }
                    break;

                case BootStage.WaitingForTap:
                    PinEndCamera(cam);
                    bool pressed = Input.GetMouseButtonDown(0) || Input.touchCount > 0 || Input.GetKeyDown(KeyCode.Space);
                    if (pressed)
                    {
                        stage = BootStage.Charging;
                        stageElapsed = 0f;
                        charge01 = 0.05f;
                    }
                    else if (stageElapsed >= IdleAutoFireSeconds)
                    {
                        // Web IDLE_MS = 10s safety auto-fire so boot-shot can never soft-lock
                        stage = BootStage.Charging;
                        stageElapsed = 0f;
                        charge01 = 0.05f;
                    }
                    break;

                case BootStage.Charging:
                    PinEndCamera(cam);
                    charge01 = Mathf.Clamp01(charge01 + dt * 1.15f);
                    bool released = Input.GetMouseButtonUp(0) || Input.GetKeyUp(KeyCode.Space);
                    // Auto-release right at the sweet-spot ideal (0.74) or on player release
                    if (charge01 >= 0.74f || (released && charge01 >= 0.25f))
                    {
                        LaunchAutoSwish();
                    }
                    break;

                case BootStage.SwishFlight:
                    float ft = Mathf.Clamp01(stageElapsed / FlightDuration);
                    if (introBall != null)
                    {
                        Vector3 p = Vector3.Lerp(ballStartPos, ballTargetPos, ft);
                        p.y += Mathf.Sin(ft * Mathf.PI) * 2.15f;
                        introBall.transform.position = p;
                        introBall.transform.Rotate(Vector3.right, -540f * dt, Space.Self);
                        if (cam != null)
                        {
                            cam.transform.LookAt(Vector3.Lerp(p, ballTargetPos, 0.55f), Vector3.up);
                            cam.fieldOfView = 66f;
                        }
                    }
                    if (ft >= 0.92f && !swishFired)
                    {
                        swishFired = true;
                        OnBootShotSwish?.Invoke();
                    }
                    if (ft >= 1f)
                    {
                        stage = BootStage.FadeOut;
                        stageElapsed = 0f;
                    }
                    break;

                case BootStage.FadeOut:
                    float totalFade = BlackHoldSeconds + BlackFadeSeconds;
                    curtainAlpha = stageElapsed < BlackHoldSeconds
                        ? 1f
                        : Mathf.Clamp01(1f - (stageElapsed - BlackHoldSeconds) / BlackFadeSeconds);
                    if (stageElapsed >= totalFade)
                    {
                        SkipIntro();
                    }
                    break;
            }
        }

        private static void PinEndCamera(Camera cam)
        {
            if (cam == null) return;
            var end = CineFrames[CineFrames.Length - 1];
            cam.transform.position = end.pos;
            cam.transform.LookAt(end.look, Vector3.up);
            cam.fieldOfView = end.fov;
        }

        private static void SampleCine(float t, out Vector3 pos, out Vector3 look, out float fov)
        {
            for (int i = 0; i < CineFrames.Length - 1; i++)
            {
                var a = CineFrames[i];
                var b = CineFrames[i + 1];
                if (t <= b.t || i == CineFrames.Length - 2)
                {
                    float u = Mathf.Clamp01((t - a.t) / Mathf.Max(0.0001f, b.t - a.t));
                    float s = u * u * (3f - 2f * u);
                    pos = Vector3.Lerp(a.pos, b.pos, s);
                    look = Vector3.Lerp(a.look, b.look, s);
                    fov = Mathf.Lerp(a.fov, b.fov, s);
                    return;
                }
            }
            var last = CineFrames[CineFrames.Length - 1];
            pos = last.pos;
            look = last.look;
            fov = last.fov;
        }

        private void LaunchAutoSwish()
        {
            CleanupBall();
            introBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            introBall.name = "BootShotIntroBall";
            introBall.transform.localScale = Vector3.one * 0.2496f; // Official 24.96cm visual diameter
            Destroy(introBall.GetComponent<Collider>());
            BasketballFactory.Apply(introBall);
            ballStartPos = new Vector3(0.18f, 2.35f, -0.32f);
            introBall.transform.position = ballStartPos;
            stage = BootStage.SwishFlight;
            stageElapsed = 0f;
        }

        private void OnGUI()
        {
            if (stage == BootStage.Inactive || Application.isBatchMode) return;
            Color prev = GUI.color;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(safe.x, Screen.height - (safe.y + safe.height), safe.width, safe.height);
            float scale = Mathf.Min(safeGui.width / 390f, safeGui.height / 600f);

            if (curtainAlpha > 0.01f)
            {
                GUI.color = new Color(0.015f, 0.02f, 0.035f, curtainAlpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            }

            if (stage == BootStage.WaitingForTap)
            {
                float pulse = 0.68f + 0.32f * Mathf.Sin(stageElapsed * 4.5f);
                var promptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(20f * scale),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(1f, 0.92f, 0.55f, pulse) }
                };
                WebParityHudRenderer.DrawShadowLabel(
                    new Rect(safeGui.x, safeGui.yMax - 140f * scale, safeGui.width, 44f * scale),
                    "按住或点击投出这一球", promptStyle, 2f * scale);
            }
            else if (stage == BootStage.Charging)
            {
                PlayerArcPowerMeter.Draw(safeGui, scale, charge01, true, 0.74f, 0.075f, new Vector3(0f, 0f, -0.05f), false);
            }

            if (stage != BootStage.FadeOut)
            {
                // Exact Web styles.css:898: right:max(12px, safe-right), top:max(12px, safe-top)
                float inset = 12f * scale;
                float skipW = 72f * scale;
                float skipH = 34f * scale;
                Rect skipRect = new Rect(safeGui.xMax - skipW - inset, safeGui.y + inset, skipW, skipH);
                if (WebParityHudRenderer.DrawCourtToolButton(skipRect, "跳过", scale))
                {
                    SkipIntro();
                }
            }

            GUI.color = prev;
        }

        private void CleanupBall()
        {
            if (introBall != null) { Destroy(introBall); introBall = null; }
        }

        private void OnDestroy()
        {
            RestoreCameraFov();
            CleanupBall();
        }
    }
}
