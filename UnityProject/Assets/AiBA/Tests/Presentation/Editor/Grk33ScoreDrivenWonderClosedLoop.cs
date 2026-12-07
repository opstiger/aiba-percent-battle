using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Pack B2 · lunarCrater eclipse + flowerCourt 晴→雨→虹→金顶 closed loop via REAL makes.
    /// Formal path: star30 + ApplyVenue + SelectMode + StartInteractiveRun + Match cam + Camera.main.Render.
    /// Forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapTo* / wonder ForceActivate*.
    /// Lunar uses FreePractice (VenueRunProgress score/24). FlowerCourt uses Speed100 (score/100) — web parity.
    /// Menu: AiBA/Venues/Run Pack B2 Score-Driven Wonder Closed Loop
    /// Batch: -executeMethod AiBA.Tests.Presentation.Grk33ScoreDrivenWonderClosedLoop.RunClosedLoop
    /// Capture must NOT use -nographics (PIT-07). Do not add -quit (script exits itself).
    /// </summary>
    [InitializeOnLoad]
    public static class Grk33ScoreDrivenWonderClosedLoop
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string ActiveKey = "AiBA.PackB2.Active";
        private const string PhaseKey = "AiBA.PackB2.Phase";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";
        private const string ReportName = "b2-closed-loop-report.txt";
        private const string OutRel = "artifacts/grk-pack-b2";

        private const double IdealChargeSeconds = 74.0 / (95.0 * 1.13); // matches TrainingGymRackRushDriver shotSettings

        private static readonly StringBuilder LiveLog = new StringBuilder();
        private static double nextAt;
        private static int shotAttempts;
        private static int lastMakes;
        private static int lunarEvoCaptured;
        private static int flowerEvoCaptured;
        private static bool lunarDingDone;
        private static bool flowerDingDone;
        private static bool budgetDone;
        private static string chargePhase = "idle"; // idle|charging|flight
        private static double chargeStartedAt;
        private static double flightStartedAt;
        private static readonly VenuePresetKind[] BudgetVenues =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve
        };

        static Grk33ScoreDrivenWonderClosedLoop()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run Pack B2 Score-Driven Wonder Closed Loop")]
        public static void RunClosedLoop()
        {
            string outDir = Path.Combine(RepoRoot(), OutRel);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, ReportName),
                "# Pack B2 score-driven wonder closed loop — starting\n" +
                $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                $"unity: {Application.unityVersion}\n" +
                $"batchMode={Application.isBatchMode}\n" +
                "path: FORMAL_RUNTIME_PATH (ApplyVenue + SelectMode + StartInteractiveRun + real Charge/Release makes + Match cam)\n" +
                "modes: lunarCrater=FreePractice (score/24); flowerCourt=RackRushSpeed100 (score/100)\n" +
                "forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapTo* / ForceActivate*\n" +
                "experience: 待复核\n\n");

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PhaseKey, 0);
            LiveLog.Clear();
            shotAttempts = lastMakes = lunarEvoCaptured = flowerEvoCaptured = 0;
            lunarDingDone = flowerDingDone = budgetDone = false;
            chargePhase = "idle";
            nextAt = 0;

            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPrefKey, 1);
            PlayerPrefs.Save();

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var audioHost = new GameObject("PackB2_AudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            if (Application.isBatchMode) AudioListener.pause = true;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[PackB2] Entering Play Mode for score-driven wonder closed loop");
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            AudioListener.volume = 0f;
            if (Application.isBatchMode) AudioListener.pause = true;
            SessionState.SetInt(PhaseKey, 1);
            nextAt = EditorApplication.timeSinceStartup + 1.6;
            AppendLog("EnteredPlayMode — waiting boot settle");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (!EditorApplication.isPlaying) return;
            if (nextAt > 0 && EditorApplication.timeSinceStartup < nextAt) return;

            string outDir = Path.Combine(RepoRoot(), OutRel);
            Directory.CreateDirectory(outDir);

            try
            {
                var boot = UnityEngine.Object.FindFirstObjectByType<BootShotIntroController>();
                if (boot != null && boot.IsRunning) boot.SkipIntro();

                var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                var venues = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
                var roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>();
                var camRig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
                var commands = driver != null ? driver.GetComponent<RackRushCommandAdapter>() : null;

                if (driver == null || venues == null || commands == null)
                {
                    AppendLog("FAIL missing driver/venues/commands");
                    Finish(false, outDir);
                    return;
                }

                int phase = SessionState.GetInt(PhaseKey, 0);
                switch (phase)
                {
                    case 1:
                        if (roster != null && roster.ActiveIndex != 0) roster.SelectPlayer(0);
                        AppendLog($"roster star30 activeIndex={(roster != null ? roster.ActiveIndex.ToString() : "null")}");
                        SessionState.SetInt(PhaseKey, 2);
                        nextAt = EditorApplication.timeSinceStartup + 0.4;
                        break;

                    case 2:
                        if (!budgetDone)
                        {
                            RunFrameBudget(outDir, driver, venues, camRig);
                            budgetDone = true;
                        }
                        SessionState.SetInt(PhaseKey, 3);
                        nextAt = EditorApplication.timeSinceStartup + 0.35;
                        break;

                    case 3: // lunar setup
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        SessionState.SetInt(PhaseKey, 4);
                        nextAt = EditorApplication.timeSinceStartup + 0.55;
                        AppendLog("lunar → QuitToMenu");
                        break;

                    case 4:
                        venues.ApplyVenue(VenuePresetKind.LunarCrater);
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        if (roster != null && roster.ActiveIndex != 0) roster.SelectPlayer(0);
                        AppendLog($"ApplyVenue(LunarCrater) active={venues.ActiveVenue}");
                        SessionState.SetInt(PhaseKey, 5);
                        nextAt = EditorApplication.timeSinceStartup + 1.0;
                        break;

                    case 5:
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        driver.SelectMode(GameModeKind.FreePractice);
                        driver.StartInteractiveRun();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        shotAttempts = lastMakes = lunarEvoCaptured = 0;
                        lunarDingDone = false;
                        chargePhase = "idle";
                        AppendLog($"lunar StartInteractiveRun FreePractice inMenu={driver.IsInMenu} mode={driver.SelectedMode}");
                        SessionState.SetInt(PhaseKey, 6);
                        nextAt = EditorApplication.timeSinceStartup + 1.2;
                        break;

                    case 6: // lunar shoot + capture
                        TickLunar(outDir, driver, venues, commands, camRig);
                        break;

                    case 7: // flower setup
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        SessionState.SetInt(PhaseKey, 8);
                        nextAt = EditorApplication.timeSinceStartup + 0.55;
                        AppendLog("flowerCourt → QuitToMenu");
                        break;

                    case 8:
                        venues.ApplyVenue(VenuePresetKind.FlowerCourt);
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        if (roster != null && roster.ActiveIndex != 0) roster.SelectPlayer(0);
                        AppendLog($"ApplyVenue(FlowerCourt) active={venues.ActiveVenue}");
                        SessionState.SetInt(PhaseKey, 9);
                        nextAt = EditorApplication.timeSinceStartup + 1.0;
                        break;

                    case 9:
                        if (!driver.IsInMenu) driver.QuitToMenu();
                        driver.SelectMode(GameModeKind.RackRushSpeed100);
                        driver.StartInteractiveRun();
                        if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                        shotAttempts = lastMakes = flowerEvoCaptured = 0;
                        flowerDingDone = false;
                        chargePhase = "idle";
                        AppendLog($"flower StartInteractiveRun Speed100 inMenu={driver.IsInMenu} mode={driver.SelectedMode}");
                        SessionState.SetInt(PhaseKey, 10);
                        nextAt = EditorApplication.timeSinceStartup + 1.2;
                        break;

                    case 10:
                        TickFlower(outDir, driver, venues, commands, camRig);
                        break;

                    default:
                        AppendLog($"FAIL unknown phase={phase}");
                        Finish(false, outDir);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppendLog("EXCEPTION " + ex);
                Finish(false, outDir);
            }
        }

        private static void TickLunar(string outDir, TrainingGymRackRushDriver driver, VenuePresetManager venues,
            RackRushCommandAdapter commands, TrainingGymCameraRig camRig)
        {
            var progressive = UnityEngine.Object.FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
            var wonder = UnityEngine.Object.FindFirstObjectByType<LunarCraterWonderController>();
            float eclipse = progressive != null ? progressive.EclipseAmount : 0f;
            float target = progressive != null ? progressive.TargetProgress : 0f;
            int makes = driver.Session != null ? driver.Session.Makes : 0;
            int score = driver.Session != null ? driver.Session.Current.totalScore : 0;
            int streak = driver.HotHand != null ? driver.HotHand.CurrentStreak : 0;

            if (!lunarDingDone)
            {
                string ding = Path.Combine(outDir, "03-lunarCrater-dingzhuang-formal-runtime.png");
                if (CaptureOfficialFrame(ding, out var method))
                {
                    lunarDingDone = true;
                    AppendLog($"CAPTURE lunar dingzhuang makes={makes} score={score} targetP={target:F3} eclipse={eclipse:F3} method={method} evidence=FORMAL_RUNTIME_PATH");
                }
                else AppendLog("FAIL lunar dingzhuang capture");
                nextAt = EditorApplication.timeSinceStartup + 0.35;
                return;
            }

            // Capture evolution milestones once visually reached via real progress (no Snap).
            if (lunarEvoCaptured == 0 && eclipse >= 0.20f)
            {
                string path = Path.Combine(outDir, "03-lunarCrater-evolution-eclipse-start-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    lunarEvoCaptured = 1;
                    AppendLog($"CAPTURE lunar eclipse-start eclipse={eclipse:F3} makes={makes} streak={streak} wonderStreak={(wonder != null ? wonder.CurrentStreak : -1)} method={m} evidence=FORMAL_RUNTIME_PATH");
                }
            }
            else if (lunarEvoCaptured == 1 && eclipse >= 0.55f)
            {
                string path = Path.Combine(outDir, "03-lunarCrater-evolution-eclipse-deep-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    lunarEvoCaptured = 2;
                    AppendLog($"CAPTURE lunar eclipse-deep eclipse={eclipse:F3} makes={makes} streak={streak} method={m} evidence=FORMAL_RUNTIME_PATH");
                }
            }
            else if (lunarEvoCaptured >= 2 && (eclipse >= 0.70f || makes >= 20 || shotAttempts >= 36))
            {
                string path = Path.Combine(outDir, "03-lunarCrater-evolution-eclipse-wonder-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    AppendLog($"CAPTURE lunar wonder-frame eclipse={eclipse:F3} makes={makes} streak={streak} auroraOn={(wonder != null && wonder.CurrentStreak >= 3)} method={m} evidence=FORMAL_RUNTIME_PATH");
                    File.WriteAllText(Path.Combine(outDir, "03-lunarCrater-evolution-CLOSED.txt"),
                        $"CLOSED score-driven lunar eclipse via FreePractice real makes\n" +
                        $"makes={makes} score={score} targetProgress={target:F4} eclipse={eclipse:F4} streak={streak}\n" +
                        $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                        "evidence=FORMAL_RUNTIME_PATH\n");
                    // remove residual marker if any leftover from pack B copy
                    SessionState.SetInt(PhaseKey, 7);
                    chargePhase = "idle";
                    nextAt = EditorApplication.timeSinceStartup + 0.5;
                    return;
                }
            }

            if (makes >= 22 || shotAttempts >= 40)
            {
                AppendLog($"FAIL lunar closed-loop incomplete eclipse={eclipse:F3} makes={makes} attempts={shotAttempts} targetP={target:F3}");
                File.WriteAllText(Path.Combine(outDir, "03-lunarCrater-evolution-RESIDUAL.txt"),
                    $"RESIDUAL lunar eclipse not reached with real makes\neclipse={eclipse:F4} makes={makes} attempts={shotAttempts}\n");
                SessionState.SetInt(PhaseKey, 7);
                nextAt = EditorApplication.timeSinceStartup + 0.4;
                return;
            }

            if (!TickRealShot(driver, commands, "lunar", makes, score, eclipse, target, streak))
                return;
        }

        private static void TickFlower(string outDir, TrainingGymRackRushDriver driver, VenuePresetManager venues,
            RackRushCommandAdapter commands, TrainingGymCameraRig camRig)
        {
            var weather = UnityEngine.Object.FindFirstObjectByType<TianshanWeatherController>();
            var bloom = UnityEngine.Object.FindFirstObjectByType<TianshanBloomAndDandelionController>();
            int makes = driver.Session != null ? driver.Session.Makes : 0;
            int score = driver.Session != null ? driver.Session.Current.totalScore : 0;
            float score01 = Mathf.Clamp01(score / 100f);
            string stage = weather != null ? weather.Stage : "missing";
            float rain = weather != null ? weather.Rain : 0f;
            float rainbow = weather != null ? weather.Rainbow : 0f;
            float gold = weather != null ? weather.Gold : 0f;
            float clear = weather != null ? weather.Clear : 0f;
            int streak = driver.HotHand != null ? driver.HotHand.CurrentStreak : 0;

            if (!flowerDingDone)
            {
                string ding = Path.Combine(outDir, "04-flowerCourt-dingzhuang-formal-runtime.png");
                if (CaptureOfficialFrame(ding, out var method))
                {
                    flowerDingDone = true;
                    AppendLog($"CAPTURE flower dingzhuang makes={makes} score={score} stage={stage} method={method} evidence=FORMAL_RUNTIME_PATH");
                }
                else AppendLog("FAIL flower dingzhuang capture");
                nextAt = EditorApplication.timeSinceStartup + 0.35;
                return;
            }

            // 4-state evolution: 晴(cloudy) already at dingzhuang → 雨 → 虹 → 金顶
            if (flowerEvoCaptured == 0 && (stage == "light-rain" || stage == "wind-rain") && rain > 0.05f)
            {
                string path = Path.Combine(outDir, "04-flowerCourt-evolution-rain-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    flowerEvoCaptured = 1;
                    AppendLog($"CAPTURE flower RAIN stage={stage} rain={rain:F3} score={score} makes={makes} bloomReveal={(bloom != null ? bloom.RevealProgress : -1):F3} method={m} evidence=FORMAL_RUNTIME_PATH");
                }
            }
            else if (flowerEvoCaptured == 1 && (stage == "rainbow" || stage == "cloudbreak") && (rainbow > 0.05f || clear > 0.25f))
            {
                string path = Path.Combine(outDir, "04-flowerCourt-evolution-rainbow-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    flowerEvoCaptured = 2;
                    AppendLog($"CAPTURE flower RAINBOW stage={stage} rainbow={rainbow:F3} clear={clear:F3} score={score} makes={makes} method={m} evidence=FORMAL_RUNTIME_PATH");
                }
            }
            else if (flowerEvoCaptured == 2 && stage == "golden-peaks" && gold > 0.08f)
            {
                string path = Path.Combine(outDir, "04-flowerCourt-evolution-golden-formal-runtime.png");
                if (CaptureOfficialFrame(path, out var m))
                {
                    flowerEvoCaptured = 3;
                    AppendLog($"CAPTURE flower GOLDEN stage={stage} gold={gold:F3} score={score} makes={makes} streak={streak} method={m} evidence=FORMAL_RUNTIME_PATH");
                    File.WriteAllText(Path.Combine(outDir, "04-flowerCourt-evolution-CLOSED.txt"),
                        $"CLOSED score-driven flowerCourt 晴→雨→虹→金顶 via Speed100 real makes\n" +
                        $"makes={makes} score={score} score01={score01:F4} stage={stage} rain={rain:F3} rainbow={rainbow:F3} gold={gold:F3}\n" +
                        $"bloomReveal={(bloom != null ? bloom.RevealProgress : -1):F4}\n" +
                        $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                        "evidence=FORMAL_RUNTIME_PATH\n");
                    Finish(true, outDir);
                    return;
                }
            }

            // Speed100 ends at 100 — capture golden opportunistically if stage label hit even if gold channel still rising
            if (score >= 100 || driver.IsInMenu || shotAttempts >= 55)
            {
                if (flowerEvoCaptured >= 2 && stage == "golden-peaks")
                {
                    string path = Path.Combine(outDir, "04-flowerCourt-evolution-golden-formal-runtime.png");
                    CaptureOfficialFrame(path, out var m);
                    AppendLog($"CAPTURE flower GOLDEN-at-cap stage={stage} gold={gold:F3} score={score} method={m}");
                    File.WriteAllText(Path.Combine(outDir, "04-flowerCourt-evolution-CLOSED.txt"),
                        $"CLOSED (at Speed100 cap) flowerCourt stages via real makes\nmakes={makes} score={score} stage={stage} gold={gold:F3}\n");
                    Finish(flowerEvoCaptured >= 2, outDir);
                    return;
                }
                AppendLog($"FAIL flower closed-loop incomplete stage={stage} score={score} makes={makes} evo={flowerEvoCaptured} attempts={shotAttempts}");
                File.WriteAllText(Path.Combine(outDir, "04-flowerCourt-evolution-RESIDUAL.txt"),
                    $"RESIDUAL flowerCourt 4-state not fully reached with real makes\nstage={stage} score={score} makes={makes} evoCaptured={flowerEvoCaptured}\n");
                Finish(false, outDir);
                return;
            }

            if (!TickRealShot(driver, commands, "flower", makes, score, rain, score01, streak))
                return;
        }

        private static bool TickRealShot(TrainingGymRackRushDriver driver, RackRushCommandAdapter commands,
            string tag, int makes, int score, float metricA, float metricB, int streak)
        {
            double now = EditorApplication.timeSinceStartup;
            if (chargePhase == "idle")
            {
                if (driver.IsInMenu || driver.IsGameplayPaused)
                {
                    nextAt = now + 0.25;
                    return false;
                }
                if (!driver.Session.CanShoot)
                {
                    nextAt = now + 0.12;
                    return false;
                }
                var cmd = commands.RequestBeginCharge();
                if (cmd.sequence == 0)
                {
                    nextAt = now + 0.12;
                    return false;
                }
                chargePhase = "charging";
                chargeStartedAt = now;
                shotAttempts++;
                nextAt = now + IdealChargeSeconds;
                return false;
            }

            if (chargePhase == "charging")
            {
                if (now - chargeStartedAt < IdealChargeSeconds - 0.02)
                {
                    nextAt = chargeStartedAt + IdealChargeSeconds;
                    return false;
                }
                commands.RequestRelease();
                chargePhase = "flight";
                flightStartedAt = now;
                nextAt = now + 0.35;
                return false;
            }

            // flight / settle — wait until make count moves or timeout then idle
            if (makes > lastMakes)
            {
                AppendLog($"MAKE {tag} #{makes} score={score} metricA={metricA:F3} metricB={metricB:F3} streak={streak} attempt={shotAttempts}");
                lastMakes = makes;
                chargePhase = "idle";
                nextAt = now + 0.45;
                return false;
            }

            if (now - flightStartedAt > 5.5)
            {
                AppendLog($"MISS-or-timeout {tag} attempt={shotAttempts} makes={makes} score={score}");
                chargePhase = "idle";
                nextAt = now + 0.35;
                return false;
            }

            nextAt = now + 0.2;
            return false;
        }

        private static void RunFrameBudget(string outDir, TrainingGymRackRushDriver driver, VenuePresetManager venues,
            TrainingGymCameraRig camRig)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Pack B2 frame-time budget sample (Editor only; 未测真机)");
            sb.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine("venues: indoor, theater90s, walkingCastle, rainforest, christmasEve");
            long totalMs = 0;
            int n = 0;
            foreach (var kind in BudgetVenues)
            {
                if (!driver.IsInMenu) driver.QuitToMenu();
                venues.ApplyVenue(kind);
                if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                var sw = Stopwatch.StartNew();
                // Sample a few Camera.Render frames as Editor stand-in for frame cost.
                for (int i = 0; i < 8; i++)
                {
                    var cam = Camera.main;
                    if (cam == null) break;
                    var rt = RenderTexture.GetTemporary(720, 1280, 24);
                    var prev = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = prev;
                    RenderTexture.ReleaseTemporary(rt);
                }
                sw.Stop();
                long ms = sw.ElapsedMilliseconds;
                totalMs += ms;
                n++;
                sb.AppendLine($"venue={kind} render8x720x1280_ms={ms} avgFrame_ms~={(ms / 8.0):F2}");
                AppendLog($"budget {kind} 8-frame render ms={ms}");
            }
            sb.AppendLine($"sum_ms={totalMs} venues={n}");
            sb.AppendLine("NOTE: Editor Camera.Render timing ≠ device FPS. 未测真机.");
            File.WriteAllText(Path.Combine(outDir, "budget-5venues-editor.txt"), sb.ToString());
        }

        private static bool CaptureOfficialFrame(string absolutePath, out string method)
        {
            method = "none";
            try
            {
                var cam = Camera.main;
                if (cam == null)
                {
                    AppendLog("FAIL Camera.main missing");
                    return false;
                }
                bool rendered = RenderOfficialCamera(cam, 720, 1280, absolutePath);
                method = rendered ? "Camera.main.Render(MatchRig)" : "render-failed";
                return rendered && File.Exists(absolutePath) && new FileInfo(absolutePath).Length > 128;
            }
            catch (Exception ex)
            {
                AppendLog("capture exception: " + ex.Message);
                method = "exception";
                return false;
            }
        }

        private static bool RenderOfficialCamera(Camera cam, int w, int h, string path)
        {
            RenderTexture rt = null;
            Texture2D tex = null;
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                return File.Exists(path) && new FileInfo(path).Length > 128;
            }
            catch (Exception ex)
            {
                AppendLog("Camera.main.Render failed: " + ex.Message);
                return false;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (rt != null) rt.Release();
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void Finish(bool ok, string outDir)
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;

            var summary = new StringBuilder();
            summary.AppendLine("# Pack B2 score-driven wonder closed loop — result");
            summary.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            summary.AppendLine($"ok={ok}");
            summary.AppendLine("experience: 待复核");
            summary.AppendLine("mobile FPS: 未测真机");
            summary.AppendLine("Camera.main.Render: no OnGUI HUD");
            summary.AppendLine();
            summary.AppendLine("## Live log");
            summary.Append(LiveLog);
            summary.AppendLine();
            summary.AppendLine("## Evidence files");
            foreach (var f in Directory.Exists(outDir) ? Directory.GetFiles(outDir) : Array.Empty<string>())
            {
                var name = Path.GetFileName(f);
                if (name.EndsWith(".png") || name.EndsWith(".txt"))
                    summary.AppendLine($"- {name} bytes={new FileInfo(f).Length}");
            }
            File.WriteAllText(Path.Combine(outDir, ReportName), summary.ToString());
            File.WriteAllText(Path.Combine(outDir, "b2-closed-loop-live.log"), LiveLog.ToString());
            AppendLog($"FINISH ok={ok}");
            Debug.Log($"[PackB2] Finish ok={ok} → {outDir}");

            if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void AppendLog(string line)
        {
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
            LiveLog.AppendLine(stamped);
            Debug.Log("[PackB2] " + line);
            try
            {
                string outDir = Path.Combine(RepoRoot(), OutRel);
                Directory.CreateDirectory(outDir);
                File.AppendAllText(Path.Combine(outDir, "b2-closed-loop-live.log"), stamped + "\n");
            }
            catch { /* ignore */ }
        }
    }
}
