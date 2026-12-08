using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-14 · Hero Moments screen FX (gold vignette pulse + edge speed lines + hoop-entry shockwave).
    /// Web sources: <c>src/hero-moments.js</c> (trigger gates) + <c>src/presentation/cinematics.js</c>
    /// (letterbox / heroFocus DOF / heroBallRate slow-mo). Unity side is visual-only:
    /// never sets <see cref="Time.timeScale"/> (PIT-02) — slow-mo is approximated by
    /// vignette/speed-line pulse timing, not world freeze. Victory orbit/confetti stays
    /// NIGHT-07 <see cref="VictoryCinematicController"/> (PIT-04 gap-fill only).
    /// Auto-mounts via RuntimeInitialize; binds NoticePublished without editing dirty
    /// RackRushSession / TrainingGymRackRushDriver.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroMomentScreenFxController : MonoBehaviour
    {
        public enum HeroScreenFxKind
        {
            None = 0,
            BuzzerBeater = 1,
            Midcourt10 = 2,
            WinningShot = 3
        }

        public enum HeroScreenFxPhase
        {
            Idle = 0,
            Release = 1,
            Flight = 2,
            HoopEntry = 3
        }

        /// <summary>Web Speed 100 / Percent Battle target.</summary>
        public const int SpeedTargetPoints = 100;

        /// <summary>Rack-rush buzzer window (~1s at 60Hz) — matches ArenaBillboard heuristic.</summary>
        public const int BuzzerWindowTicks = 60;

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;
        private bool built;
        private bool verifyForcedActive;
        private bool pendingHeroRelease;
        private HeroScreenFxKind pendingKind;

        private HeroScreenFxKind activeKind;
        private HeroScreenFxPhase phase;
        private float phaseAge;
        private float vignetteStrength;
        private float speedLineStrength;
        private float shockwaveStrength;
        private float shockwaveRadius;
        private float fovPunch;

        private Transform fxRoot;
        private Transform camAttach;
        private MeshRenderer vignetteMr;
        private Material vignetteMat;
        private Texture2D vignetteTex;
        private MeshRenderer[] speedLineMrs = new MeshRenderer[12];
        private Material speedLineMat;
        private Transform shockwaveXf;
        private MeshRenderer shockwaveMr;
        private Material shockwaveMat;
        private Texture2D shockwaveTex;
        private Camera boundCam;
        private float baseFov = 42f;
        private bool hasBaseFov;

        // Letterbox bars (Web lbT/lbB cinematic bars) — thin gold-tinted edge strips.
        private MeshRenderer letterTopMr;
        private MeshRenderer letterBotMr;
        private Material letterMat;

        public bool IsBuilt => built;
        public bool IsActive => phase != HeroScreenFxPhase.Idle && (vignetteStrength > 0.02f || speedLineStrength > 0.02f || shockwaveStrength > 0.02f);
        public HeroScreenFxKind ActiveKind => activeKind;
        public HeroScreenFxPhase Phase => phase;
        public float VignetteStrength => vignetteStrength;
        public float SpeedLineStrength => speedLineStrength;
        public float ShockwaveStrength => shockwaveStrength;
        public float ShockwaveRadius => shockwaveRadius;
        public bool IsPaused => lastPaused;
        public bool HasLiveDriver => liveDriver != null;
        public bool IsNoticeSubscribed => noticeSubscribed;
        public bool RimOcclusionSafe => shockwaveStrength <= 0f || shockwaveRadius >= 0.75f; // hollow ring, never a solid disk over rim

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<HeroMomentScreenFxController>() != null) return;
            // PIT-04: do not fight VictoryCinematicController — coexist; we only own screen FX.
            var driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null) return;
            driver.gameObject.AddComponent<HeroMomentScreenFxController>();
        }

        private void Awake()
        {
            EnsureBuilt();
            ResolveDriver();
        }

        private void OnEnable()
        {
            ResolveDriver();
            TrySubscribe();
        }

        private void Start()
        {
            ResolveDriver();
            TrySubscribe();
            SyncPause();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            RestoreFov();
            DestroyOwned(vignetteMat);
            DestroyOwned(speedLineMat);
            DestroyOwned(shockwaveMat);
            DestroyOwned(letterMat);
            DestroyOwned(vignetteTex);
            DestroyOwned(shockwaveTex);
        }

        private void LateUpdate()
        {
            if (verifyForcedActive) return;
            if (liveDriver == null) ResolveDriver();
            TrySubscribe();
            SyncPause();
            if (!lastPaused) StepInternal(Time.deltaTime);
            BindToCamera(Camera.main);
            ApplyVisuals();
        }

        /// <summary>Verifier: build overlays + keep LateUpdate from overwriting.</summary>
        public void ForceActivateForVerify(Camera cam = null)
        {
            EnsureBuilt();
            verifyForcedActive = true;
            SetPaused(false);
            ResetFx();
            BindToCamera(cam != null ? cam : Camera.main);
            ApplyVisuals();
        }

        public void SetPaused(bool paused)
        {
            EnsureBuilt();
            lastPaused = paused;
        }

        public void ResetFx()
        {
            EnsureBuilt();
            activeKind = HeroScreenFxKind.None;
            phase = HeroScreenFxPhase.Idle;
            phaseAge = 0f;
            vignetteStrength = 0f;
            speedLineStrength = 0f;
            shockwaveStrength = 0f;
            shockwaveRadius = 0.4f;
            fovPunch = 0f;
            pendingHeroRelease = false;
            pendingKind = HeroScreenFxKind.None;
            RestoreFov();
            ApplyVisuals();
        }

        /// <summary>Release / flight cinematic (Web startHero letterbox + heroFocus).</summary>
        public void TriggerRelease(HeroScreenFxKind kind)
        {
            if (kind == HeroScreenFxKind.None) return;
            EnsureBuilt();
            activeKind = kind;
            phase = HeroScreenFxPhase.Release;
            phaseAge = 0f;
            // Soft gold vignette + speed lines; no shockwave yet (hoop not entered).
            vignetteStrength = Mathf.Max(vignetteStrength, kind == HeroScreenFxKind.Midcourt10 ? 0.72f : 0.58f);
            speedLineStrength = Mathf.Max(speedLineStrength, kind == HeroScreenFxKind.BuzzerBeater ? 0.85f : 0.65f);
            shockwaveStrength = 0f;
            shockwaveRadius = 0.35f;
            fovPunch = kind == HeroScreenFxKind.WinningShot ? 2.2f : 1.4f;
            ApplyVisuals();
        }

        /// <summary>Hoop-entry / net cut (Web cut==="net" / made post window).</summary>
        public void TriggerHoopEntry(HeroScreenFxKind kind)
        {
            if (kind == HeroScreenFxKind.None) kind = activeKind != HeroScreenFxKind.None ? activeKind : HeroScreenFxKind.BuzzerBeater;
            EnsureBuilt();
            activeKind = kind;
            phase = HeroScreenFxPhase.HoopEntry;
            phaseAge = 0f;
            vignetteStrength = Mathf.Max(vignetteStrength, 0.55f);
            speedLineStrength = Mathf.Max(speedLineStrength * 0.55f, 0.35f);
            shockwaveStrength = 1f;
            shockwaveRadius = 0.75f;
            fovPunch = Mathf.Max(fovPunch, 3.2f);
            ApplyVisuals();
        }

        public void StepTime(float dt)
        {
            EnsureBuilt();
            if (lastPaused) { ApplyVisuals(); return; }
            StepInternal(dt);
            ApplyVisuals();
        }

        public void EditorCapturePump(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                StepTime(1f / 30f);
                t += 1f / 30f;
            }
        }

        /// <summary>Classify from notice + live session (honest Web gate approximation).</summary>
        public static HeroScreenFxKind ClassifyHero(
            RackRushNotice notice,
            TrainingGymRackRushDriver driver,
            bool atRelease)
        {
            if (driver == null) return HeroScreenFxKind.None;

            var hot = driver.HotHand;
            if (!atRelease && hot != null)
            {
                if (hot.LastHeroMoment == HeroMomentKind.BuzzerBeater) return HeroScreenFxKind.BuzzerBeater;
                if (hot.LastHeroMoment == HeroMomentKind.HalfcourtSuper10) return HeroScreenFxKind.Midcourt10;
            }

            if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                if (!made) return HeroScreenFxKind.None;
                if (notice.points >= 10) return HeroScreenFxKind.Midcourt10;
                if (IsBuzzerWindow(driver)) return HeroScreenFxKind.BuzzerBeater;
                if (IsWinningMake(driver, notice.points)) return HeroScreenFxKind.WinningShot;
                return HeroScreenFxKind.None;
            }

            if (notice.kind == RackRushEvent.BallReleased)
            {
                // Web shouldHero at spawn: terminal final buzzed OR speed score+val>=target.
                if (IsBuzzerWindow(driver)) return HeroScreenFxKind.BuzzerBeater;
                if (IsLikelyWinningRelease(driver)) return HeroScreenFxKind.WinningShot;
                if (IsLikelyMidcourtSpot(driver)) return HeroScreenFxKind.Midcourt10;
                return HeroScreenFxKind.None;
            }

            return HeroScreenFxKind.None;
        }

        public static bool IsBuzzerWindow(TrainingGymRackRushDriver driver)
        {
            if (driver == null || driver.Session == null) return false;
            var mode = driver.SelectedMode;
            // Speed / battle use elapsed clock, not countdown — skip tick heuristic.
            if (mode == GameModeKind.RackRushSpeed100 || mode == GameModeKind.PercentBattle)
                return false;
            return driver.Session.Current.remainingTicks <= BuzzerWindowTicks;
        }

        public static bool IsWinningMake(TrainingGymRackRushDriver driver, int points)
        {
            if (driver == null || driver.Session == null || points <= 0) return false;
            var mode = driver.SelectedMode;
            if (mode != GameModeKind.RackRushSpeed100 && mode != GameModeKind.PercentBattle)
                return false;
            int before = driver.Session.Current.totalScore;
            // Notice may already include points in totalScore; check both orderings.
            return (before < SpeedTargetPoints && before + points >= SpeedTargetPoints)
                   || (before >= SpeedTargetPoints && before - points < SpeedTargetPoints);
        }

        public static bool IsLikelyWinningRelease(TrainingGymRackRushDriver driver)
        {
            if (driver == null || driver.Session == null) return false;
            var mode = driver.SelectedMode;
            if (mode != GameModeKind.RackRushSpeed100 && mode != GameModeKind.PercentBattle)
                return false;
            int score = driver.Session.Current.totalScore;
            // Arm when within one money/deep ball of target (honest Speed finish window).
            return score >= SpeedTargetPoints - 10 && score < SpeedTargetPoints;
        }

        public static bool IsLikelyMidcourtSpot(TrainingGymRackRushDriver driver)
        {
            if (driver == null || driver.Session == null) return false;
            try
            {
                var o = driver.Session.CurrentShooterOrigin;
                // GameModeRules Halfcourt 10PT origin ≈ (0, 2.52, 4.245) in battle space;
                // gym Z toward hoop is negative — accept far-arc distance from hoop.
                Vector3 shooter = RackRushScenePresenter.ToVector3(o);
                float dist = Vector2.Distance(new Vector2(shooter.x, shooter.z), new Vector2(TrainingGymConfig.HoopCenter.x, TrainingGymConfig.HoopCenter.z));
                return dist >= 11.5f; // ~logo / halfcourt range
            }
            catch { return false; }
        }

        private void StepInternal(float dt)
        {
            float safe = Mathf.Clamp(dt, 0f, 0.1f);
            if (phase == HeroScreenFxPhase.Idle)
            {
                Decay(ref vignetteStrength, safe, 1.8f);
                Decay(ref speedLineStrength, safe, 2.4f);
                Decay(ref shockwaveStrength, safe, 2.0f);
                Decay(ref fovPunch, safe, 3.5f);
                return;
            }

            phaseAge += safe;

            if (phase == HeroScreenFxPhase.Release)
            {
                // Pulse vignette (Web letterbox up), keep speed lines alive into flight.
                vignetteStrength = Mathf.Clamp01(vignetteStrength + Mathf.Sin(phaseAge * 9f) * 0.04f * safe * 60f);
                vignetteStrength = Mathf.Clamp01(Mathf.Lerp(vignetteStrength, 0.48f, safe * 0.55f));
                speedLineStrength = Mathf.Clamp01(Mathf.Lerp(speedLineStrength, 0.55f, safe * 0.8f));
                if (phaseAge > 0.34f)
                {
                    phase = HeroScreenFxPhase.Flight;
                    phaseAge = 0f;
                }
            }
            else if (phase == HeroScreenFxPhase.Flight)
            {
                // Milder flight hold (Web heroBallRate flight ~0.87 — visual only).
                vignetteStrength = Mathf.Clamp01(Mathf.Lerp(vignetteStrength, 0.32f, safe * 1.1f));
                speedLineStrength = Mathf.Clamp01(Mathf.Lerp(speedLineStrength, 0.28f, safe * 1.2f));
                if (phaseAge > 1.35f)
                {
                    // Timed out without make — fade out.
                    phase = HeroScreenFxPhase.Idle;
                    activeKind = HeroScreenFxKind.None;
                }
            }
            else if (phase == HeroScreenFxPhase.HoopEntry)
            {
                // Expanding hollow shockwave; center stays clear so rim/net stay visible.
                shockwaveRadius = Mathf.Lerp(0.75f, 3.2f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseAge / 0.42f)));
                shockwaveStrength = Mathf.Clamp01(1.05f - phaseAge * 1.55f);
                vignetteStrength = Mathf.Clamp01(Mathf.Lerp(vignetteStrength, 0.22f, safe * 1.4f));
                speedLineStrength = Mathf.Clamp01(speedLineStrength - safe * 1.8f);
                fovPunch = Mathf.Clamp(fovPunch - safe * 6f, 0f, 8f);
                if (phaseAge > 0.72f)
                {
                    phase = HeroScreenFxPhase.Idle;
                    activeKind = HeroScreenFxKind.None;
                }
            }

            Decay(ref fovPunch, safe, 2.2f);
        }

        private static void Decay(ref float v, float dt, float rate)
        {
            if (v <= 0f) { v = 0f; return; }
            v = Mathf.Max(0f, v - dt * rate);
        }

        private void ApplyVisuals()
        {
            if (!built) return;
            BindToCamera(boundCam != null ? boundCam : Camera.main);

            bool showOverlay = vignetteStrength > 0.02f || speedLineStrength > 0.02f;
            if (vignetteMr != null)
            {
                vignetteMr.enabled = showOverlay && vignetteStrength > 0.02f;
                if (vignetteMat != null)
                {
                    Color c = KindTint(activeKind);
                    c.a = Mathf.Clamp01(0.12f + 0.55f * vignetteStrength);
                    SetMatColor(vignetteMat, c);
                }
            }

            if (letterTopMr != null)
            {
                bool bars = showOverlay && vignetteStrength > 0.08f;
                letterTopMr.enabled = bars;
                letterBotMr.enabled = bars;
                if (letterMat != null)
                {
                    Color lc = KindTint(activeKind);
                    lc.a = Mathf.Clamp01(0.35f + 0.45f * vignetteStrength);
                    SetMatColor(letterMat, lc);
                }
            }

            for (int i = 0; i < speedLineMrs.Length; i++)
            {
                if (speedLineMrs[i] == null) continue;
                bool on = speedLineStrength > 0.04f;
                speedLineMrs[i].enabled = on;
                if (!on || speedLineMat == null) continue;
                float flicker = 0.65f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * (14f + i * 1.7f) + i);
                if (lastPaused) flicker = 0.85f;
                Color sc = new Color(1f, 0.92f, 0.55f, Mathf.Clamp01(speedLineStrength * flicker * 0.75f));
                // Shared mat — set once per frame after loop would overwrite; use renderer material instance if needed.
            }
            if (speedLineMat != null && speedLineStrength > 0.04f)
            {
                float flicker = lastPaused ? 0.9f : (0.7f + 0.3f * Mathf.Sin(Time.realtimeSinceStartup * 16f));
                SetMatColor(speedLineMat, new Color(1f, 0.9f, 0.45f, Mathf.Clamp01(speedLineStrength * flicker * 0.7f)));
            }

            if (shockwaveXf != null && shockwaveMr != null)
            {
                bool sw = shockwaveStrength > 0.03f;
                shockwaveMr.enabled = sw;
                shockwaveXf.gameObject.SetActive(sw);
                if (sw)
                {
                    shockwaveXf.position = TrainingGymConfig.HoopCenter;
                    // Hollow ring scale — inner hole keeps rim visible (task: do not occlude rim/net).
                    float s = Mathf.Max(0.75f, shockwaveRadius);
                    shockwaveXf.localScale = new Vector3(s, s, s);
                    if (Camera.main != null)
                        shockwaveXf.rotation = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
                    if (shockwaveMat != null)
                    {
                        Color sc = KindTint(activeKind);
                        sc = Color.Lerp(sc, Color.white, 0.35f);
                        sc.a = Mathf.Clamp01(0.85f * shockwaveStrength);
                        SetMatColor(shockwaveMat, sc);
                    }
                }
            }

            ApplyFovPunch();
        }

        private static Color KindTint(HeroScreenFxKind kind)
        {
            switch (kind)
            {
                case HeroScreenFxKind.Midcourt10:
                    return new Color(1f, 0.78f, 0.18f, 1f); // jackpot gold
                case HeroScreenFxKind.WinningShot:
                    return new Color(1f, 0.86f, 0.35f, 1f); // champagne gold
                case HeroScreenFxKind.BuzzerBeater:
                    return new Color(1f, 0.72f, 0.22f, 1f); // clutch amber
                default:
                    return new Color(1f, 0.82f, 0.28f, 1f);
            }
        }

        private static void SetMatColor(Material mat, Color c)
        {
            mat.color = c;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        }

        private void BindToCamera(Camera cam)
        {
            if (cam == null || camAttach == null) return;
            if (boundCam != cam)
            {
                if (boundCam != null) RestoreFov();
                boundCam = cam;
                hasBaseFov = false;
            }
            if (camAttach.parent != cam.transform)
                camAttach.SetParent(cam.transform, false);
            camAttach.localPosition = Vector3.zero;
            camAttach.localRotation = Quaternion.identity;
            // Place overlays just in front of near clip.
            float z = Mathf.Max(0.12f, cam.nearClipPlane + 0.08f);
            if (vignetteMr != null)
            {
                vignetteMr.transform.localPosition = new Vector3(0f, 0f, z + 0.02f);
                vignetteMr.transform.localRotation = Quaternion.identity;
                float h = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float w = h * cam.aspect;
                vignetteMr.transform.localScale = new Vector3(w, h, 1f);
            }
            if (letterTopMr != null)
            {
                float h = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float w = h * cam.aspect;
                float bar = h * 0.07f; // Web ~7vh letterbox
                letterTopMr.transform.localPosition = new Vector3(0f, h * 0.5f - bar * 0.5f, z + 0.01f);
                letterTopMr.transform.localScale = new Vector3(w * 1.02f, bar, 1f);
                letterBotMr.transform.localPosition = new Vector3(0f, -h * 0.5f + bar * 0.5f, z + 0.01f);
                letterBotMr.transform.localScale = new Vector3(w * 1.02f, bar, 1f);
            }
            for (int i = 0; i < speedLineMrs.Length; i++)
            {
                if (speedLineMrs[i] == null) continue;
                float h = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float w = h * cam.aspect;
                float ang = (i / (float)speedLineMrs.Length) * Mathf.PI * 2f + phaseAge * 0.35f;
                // Keep lines near the frame edge (speed-line motif), not over the hoop center.
                float edge = 0.42f + 0.08f * (i % 3);
                float lx = Mathf.Cos(ang) * w * edge;
                float ly = Mathf.Sin(ang) * h * edge;
                var t = speedLineMrs[i].transform;
                t.localPosition = new Vector3(lx, ly, z + 0.015f);
                t.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg + 90f);
                float len = (0.18f + 0.12f * (i % 4)) * Mathf.Max(w, h);
                float thick = 0.008f * Mathf.Max(w, h);
                t.localScale = new Vector3(len, thick, 1f);
            }
        }

        private void ApplyFovPunch()
        {
            if (boundCam == null) return;
            if (!hasBaseFov)
            {
                baseFov = boundCam.fieldOfView;
                hasBaseFov = true;
            }
            // Subtle FOV kick as visual "impact" — not timeScale slow-mo.
            float target = baseFov + fovPunch * (phase == HeroScreenFxPhase.HoopEntry ? 1f : 0.45f);
            boundCam.fieldOfView = Mathf.Lerp(boundCam.fieldOfView, target, 0.35f);
            if (fovPunch < 0.05f && Mathf.Abs(boundCam.fieldOfView - baseFov) < 0.05f)
                boundCam.fieldOfView = baseFov;
        }

        private void RestoreFov()
        {
            if (boundCam != null && hasBaseFov)
                boundCam.fieldOfView = baseFov;
            hasBaseFov = false;
        }

        private void ResolveDriver()
        {
            if (liveDriver == null)
                liveDriver = GetComponent<TrainingGymRackRushDriver>()
                             ?? FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void TrySubscribe()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            if (subscribedSession != null && !ReferenceEquals(subscribedSession, liveDriver.Session))
                Unsubscribe();
            if (!noticeSubscribed)
            {
                liveDriver.Session.NoticePublished += HandleNotice;
                noticeSubscribed = true;
            }
            if (!snapshotSubscribed)
            {
                liveDriver.Session.SnapshotPublished += HandleSnapshot;
                snapshotSubscribed = true;
            }
            subscribedSession = liveDriver.Session;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null)
            {
                if (noticeSubscribed) subscribedSession.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) subscribedSession.SnapshotPublished -= HandleSnapshot;
            }
            else if (liveDriver != null && liveDriver.Session != null)
            {
                if (noticeSubscribed) liveDriver.Session.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) liveDriver.Session.SnapshotPublished -= HandleSnapshot;
            }
            noticeSubscribed = false;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            EnsureBuilt();
            if (notice.kind == RackRushEvent.BallReleased)
            {
                var kind = ClassifyHero(notice, liveDriver, atRelease: true);
                if (kind != HeroScreenFxKind.None)
                {
                    pendingHeroRelease = true;
                    pendingKind = kind;
                    TriggerRelease(kind);
                }
            }
            else if (notice.kind == RackRushEvent.ShotResolved)
            {
                bool made = notice.made || notice.points > 0;
                var kind = ClassifyHero(notice, liveDriver, atRelease: false);
                if (!made)
                {
                    // Miss during hero flight — soft abort (Web endHero).
                    if (phase != HeroScreenFxPhase.Idle)
                    {
                        phase = HeroScreenFxPhase.Idle;
                        activeKind = HeroScreenFxKind.None;
                    }
                    pendingHeroRelease = false;
                    return;
                }
                if (kind == HeroScreenFxKind.None && pendingHeroRelease)
                    kind = pendingKind;
                if (kind != HeroScreenFxKind.None)
                    TriggerHoopEntry(kind);
                pendingHeroRelease = false;
                pendingKind = HeroScreenFxKind.None;
            }
            else if (notice.kind == RackRushEvent.RunEnded)
            {
                ResetFx();
            }
        }

        private void HandleSnapshot(RackRushSnapshot snapshot)
        {
            if (snapshot.runId != lastRunId)
            {
                if (lastRunId >= 0) ResetFx();
                lastRunId = snapshot.runId;
            }
        }

        private void SyncPause()
        {
            if (liveDriver == null || verifyForcedActive) return;
            // PIT-02
            bool paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            if (paused != lastPaused)
                SetPaused(paused);
        }

        private void EnsureBuilt()
        {
            if (built) return;

            fxRoot = new GameObject("HeroMomentScreenFx").transform;
            fxRoot.SetParent(transform, false);

            camAttach = new GameObject("HeroScreenCamAttach").transform;
            camAttach.SetParent(fxRoot, false);

            Shader unlit = Shader.Find("AiBA/UnlitColorTransparent")
                           ?? Resources.Load<Shader>("AiBA/Shaders/AiBAUnlitColorTransparent")
                           ?? Shader.Find("Sprites/Default")
                           ?? Shader.Find("Unlit/Transparent")
                           ?? Shader.Find("Legacy Shaders/Transparent/Diffuse");
            Shader additive = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                              ?? Shader.Find("AiBA/AdditiveGlow")
                              ?? Shader.Find("Legacy Shaders/Particles/Additive")
                              ?? unlit;

            vignetteTex = BuildVignetteTexture(128);
            vignetteMat = new Material(unlit) { name = "HeroGoldVignette", mainTexture = vignetteTex };
            vignetteMat.renderQueue = 3500;
            var vigGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            vigGo.name = "GoldVignette";
            vigGo.transform.SetParent(camAttach, false);
            DestroyCollider(vigGo);
            vignetteMr = vigGo.GetComponent<MeshRenderer>();
            vignetteMr.sharedMaterial = vignetteMat;
            vignetteMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vignetteMr.receiveShadows = false;
            vignetteMr.enabled = false;

            letterMat = new Material(unlit) { name = "HeroLetterbox" };
            letterMat.renderQueue = 3510;
            letterTopMr = MakeQuad("LetterboxTop", camAttach, letterMat);
            letterBotMr = MakeQuad("LetterboxBot", camAttach, letterMat);
            letterTopMr.enabled = false;
            letterBotMr.enabled = false;

            speedLineMat = new Material(additive) { name = "HeroSpeedLines" };
            ParticleSoftTextureUtil.BindSoftAdditive(speedLineMat);
            speedLineMat.renderQueue = 3520;
            for (int i = 0; i < speedLineMrs.Length; i++)
            {
                speedLineMrs[i] = MakeQuad("SpeedLine_" + i, camAttach, speedLineMat);
                speedLineMrs[i].enabled = false;
            }

            shockwaveTex = BuildRingTexture(128);
            shockwaveMat = new Material(additive) { name = "HeroHoopShockwave", mainTexture = shockwaveTex };
            shockwaveMat.renderQueue = 3100;
            var swGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            swGo.name = "HoopEntryShockwave";
            swGo.transform.SetParent(fxRoot, false);
            DestroyCollider(swGo);
            shockwaveXf = swGo.transform;
            shockwaveMr = swGo.GetComponent<MeshRenderer>();
            shockwaveMr.sharedMaterial = shockwaveMat;
            shockwaveMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shockwaveMr.receiveShadows = false;
            shockwaveMr.enabled = false;
            shockwaveXf.position = TrainingGymConfig.HoopCenter;

            built = true;
        }

        private static MeshRenderer MakeQuad(string name, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            DestroyCollider(go);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private static Texture2D BuildVignetteTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HeroVignetteTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float cx = (size - 1) * 0.5f, cy = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx;
                float dy = (y - cy) / cy;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // Soft gold edge, transparent center — not a solid dimmer over the rim.
                float edge = Mathf.SmoothStep(0.35f, 1.05f, r);
                float a = edge * edge;
                tex.SetPixel(x, y, new Color(1f, 0.82f, 0.28f, a));
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HeroShockwaveRingTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float cx = (size - 1) * 0.5f, cy = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / cx;
                float dy = (y - cy) / cy;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // Annulus: transparent core (rim stays visible), bright ring band, soft outer falloff.
                // Large transparent core so rim/net (≈0.3m radius) stay readable through the annulus.
                float inner = Mathf.SmoothStep(0.55f, 0.68f, r);
                float outer = 1f - Mathf.SmoothStep(0.78f, 0.98f, r);
                float a = Mathf.Clamp01(inner * outer);
                tex.SetPixel(x, y, new Color(1f, 0.92f, 0.55f, a));
            }
            tex.Apply(false, false);
            return tex;
        }


        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private static void DestroyOwned(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
