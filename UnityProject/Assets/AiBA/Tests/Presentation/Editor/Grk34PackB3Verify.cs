using System;
using System.Collections.Generic;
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
    /// Pack B3 · 7-venue Web detail polish captures + GRK-31 formal-path burst + mobile budget table.
    /// Formal path: star30 + ApplyVenue + SelectMode + StartInteractiveRun + Match cam + Camera.main.Render.
    /// HUD overlay is composited from live WebParityMatchPopsController state (no ForceShow).
    /// Forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapTo* / ForceActivate*.
    /// Menu: AiBA/Venues/Run Pack B3 Flagship Polish + GRK-31 Formal Capture
    /// Batch: -executeMethod AiBA.Tests.Presentation.Grk34PackB3Verify.RunPackB3
    /// Capture must NOT use -nographics (PIT-07). Do not add -quit (script exits itself).
    /// </summary>
    [InitializeOnLoad]
    public static class Grk34PackB3Verify
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string ActiveKey = "AiBA.PackB3.Active";
        private const string PhaseKey = "AiBA.PackB3.Phase";
        private const string VenueKey = "AiBA.PackB3.Venue";
        private const string BootSeenPrefKey = "aiba_boot_shot_seen";
        private const string ReportName = "b3-pack-report.txt";
        private const string BudgetName = "b3-mobile-budget-table.tsv";
        private const string OutRel = "artifacts/grk-pack-b3";
        private const double IdealChargeSeconds = 74.0 / (95.0 * 1.13);
        private const int MaxShotAttempts = 80;

        private static readonly VenuePresetKind[] Flagships =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve
        };

        private static readonly StringBuilder LiveLog = new StringBuilder();
        private static readonly StringBuilder BudgetTsv = new StringBuilder();
        private static double nextAt;
        private static int shotAttempts;
        private static int lastMakes;
        private static string chargePhase = "idle";
        private static double chargeStartedAt;
        private static double flightStartedAt;
        private static bool capturedPop;
        private static bool capturedFinal;
        private static bool capturedCd3, capturedCd2, capturedCd1, capturedGo;
        private static double battleStartedAt;
        private static double shootDeadlineAt;

        static Grk34PackB3Verify()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
        }

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run Pack B3 Flagship Polish + GRK-31 Formal Capture")]
        public static void RunPackB3()
        {
            string outDir = Path.Combine(RepoRoot(), OutRel);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, ReportName),
                "# Pack B3 flagship polish + GRK-31 formal capture — starting\n" +
                $"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\n" +
                $"unity: {Application.unityVersion}\n" +
                $"batchMode={Application.isBatchMode}\n" +
                "path: FORMAL_RUNTIME_PATH (ApplyVenue + SelectMode + StartInteractiveRun + real Charge/Release + Match cam)\n" +
                "forbidden: ForceShow / ApplyScoreProgression / SetShotProgress / SnapTo* / ForceActivate*\n" +
                "experience: 待复核\n\n");

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetInt(VenueKey, 0);
            LiveLog.Clear();
            BudgetTsv.Clear();
            BudgetTsv.AppendLine("venue\tvertices\tparticles\tsetPass\tshaders\tnote");
            shotAttempts = lastMakes = 0;
            chargePhase = "idle";
            capturedPop = capturedFinal = capturedCd3 = capturedCd2 = capturedCd1 = capturedGo = false;
            nextAt = 0;
            battleStartedAt = shootDeadlineAt = 0;

            AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
            PlayerPrefs.SetInt(BootSeenPrefKey, 1);
            PlayerPrefs.Save();

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var audioHost = new GameObject("PackB3_AudioListener");
            audioHost.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            if (Application.isBatchMode) AudioListener.pause = true;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Debug.Log("[PackB3] Entering Play Mode for flagship polish + GRK-31 formal capture");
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
                        SessionState.SetInt(VenueKey, 0);
                        nextAt = EditorApplication.timeSinceStartup + 0.4;
                        break;

                    case 2:
                        TourNextVenue(outDir, driver, venues, camRig, setup: true);
                        break;

                    case 3:
                        TourNextVenue(outDir, driver, venues, camRig, setup: false);
                        break;

                    case 4:
                        StartPercentBattle(driver, venues, camRig);
                        break;

                    case 5:
                        TickCountdown(outDir, driver, camRig);
                        break;

                    case 6:
                        TickBattleShots(outDir, driver, commands, camRig);
                        break;

                    default:
                        AppendLog("unknown phase " + phase);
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

        private static void TourNextVenue(string outDir,
            TrainingGymRackRushDriver driver, VenuePresetManager venues, TrainingGymCameraRig camRig, bool setup)
        {
            int idx = SessionState.GetInt(VenueKey, 0);
            if (idx >= Flagships.Length)
            {
                AppendLog("7-venue tour complete, starting Percent Battle formal path");
                SessionState.SetInt(PhaseKey, 4);
                nextAt = EditorApplication.timeSinceStartup + 0.4;
                return;
            }

            var kind = Flagships[idx];
            if (setup)
            {
                if (!driver.IsInMenu) driver.QuitToMenu();
                venues.ApplyVenue(kind);
                driver.SelectMode(GameModeKind.FreePractice);
                driver.StartInteractiveRun();
                if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
                AppendLog($"tour setup {kind} inMenu={driver.IsInMenu} active={venues.ActiveVenue}");
                SessionState.SetInt(PhaseKey, 3);
                nextAt = EditorApplication.timeSinceStartup + 1.0;
                return;
            }

            var polish = UnityEngine.Object.FindFirstObjectByType<Grk34FlagshipDetailPolish>();
            AppendLog($"tour capture {kind} polishBuilt={(polish != null && polish.IsBuilt)} " +
                      $"pine={polish != null && polish.HasPineSprigs} westie={polish != null && polish.HasWestieFurDetail} " +
                      $"pistons={polish != null && polish.HasCastlePistons} badges={polish != null && polish.HasCastleBadges} " +
                      $"wings={polish != null && polish.HasButterflyVeins} rays={polish != null && polish.HasExtraGodRays} " +
                      $"webBeams={polish != null && polish.HasWebTempoBeams}");

            var cam = Camera.main;
            string slug = kind.ToString();
            Capture(cam, camRig, outDir, $"01-{slug}-wide-formal-runtime.png", null);
            CaptureCloseup(cam, camRig, outDir, kind);
            CollectBudget(kind, cam);

            SessionState.SetInt(VenueKey, idx + 1);
            SessionState.SetInt(PhaseKey, 2);
            nextAt = EditorApplication.timeSinceStartup + 0.25;
        }

        private static void StartPercentBattle(TrainingGymRackRushDriver driver, VenuePresetManager venues, TrainingGymCameraRig camRig)
        {
            if (!driver.IsInMenu) driver.QuitToMenu();
            venues.ApplyVenue(VenuePresetKind.Indoor);
            driver.SelectMode(GameModeKind.PercentBattle);
            driver.StartInteractiveRun();
            if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
            battleStartedAt = EditorApplication.timeSinceStartup;
            shootDeadlineAt = battleStartedAt + 420.0;
            shotAttempts = lastMakes = 0;
            chargePhase = "idle";
            capturedPop = capturedFinal = capturedCd3 = capturedCd2 = capturedCd1 = capturedGo = false;
            AppendLog($"PercentBattle StartInteractiveRun inMenu={driver.IsInMenu} mode={driver.SelectedMode}");
            SessionState.SetInt(PhaseKey, 5);
            nextAt = EditorApplication.timeSinceStartup + 0.35;
        }

        private static void TickCountdown(string outDir, TrainingGymRackRushDriver driver, TrainingGymCameraRig camRig)
        {
            var pops = UnityEngine.Object.FindFirstObjectByType<WebParityMatchPopsController>();
            var hook = UnityEngine.Object.FindFirstObjectByType<Grk34MatchCountdownHook>();
            var cam = Camera.main;
            double now = EditorApplication.timeSinceStartup;

            if (pops != null && pops.IsCountdownActive)
            {
                if (!capturedCd3 && pops.CountdownValue == 3 && !pops.CountdownIsGo)
                {
                    Capture(cam, camRig, outDir, "31-countdown-3-formal-runtime.png", pops);
                    capturedCd3 = true;
                    AppendLog("captured countdown 3 (live, no ForceShow)");
                }
                else if (!capturedCd2 && pops.CountdownValue == 2 && !pops.CountdownIsGo)
                {
                    Capture(cam, camRig, outDir, "31-countdown-2-formal-runtime.png", pops);
                    capturedCd2 = true;
                    AppendLog("captured countdown 2");
                }
                else if (!capturedCd1 && pops.CountdownValue == 1 && !pops.CountdownIsGo)
                {
                    Capture(cam, camRig, outDir, "31-countdown-1-formal-runtime.png", pops);
                    capturedCd1 = true;
                    AppendLog("captured countdown 1");
                }
                else if (!capturedGo && pops.CountdownIsGo)
                {
                    Capture(cam, camRig, outDir, "31-countdown-go-formal-runtime.png", pops);
                    capturedGo = true;
                    AppendLog("captured countdown GO");
                }
            }

            bool countdownDone = capturedGo || (pops != null && !pops.IsCountdownActive && capturedCd3);
            bool waitedTooLong = now - battleStartedAt > 8.0;
            if (countdownDone || (waitedTooLong && (hook == null || hook.FiredThisRun || capturedCd3 || now - battleStartedAt > 12.0)))
            {
                if (!capturedCd3)
                    AppendLog("WARN countdown 3-2-1 not observed on formal path (hook may not have fired)");
                SessionState.SetInt(PhaseKey, 6);
                nextAt = EditorApplication.timeSinceStartup + 0.2;
                return;
            }

            nextAt = EditorApplication.timeSinceStartup + 0.08;
        }

        private static void TickBattleShots(string outDir, TrainingGymRackRushDriver driver,
            RackRushCommandAdapter commands, TrainingGymCameraRig camRig)
        {
            var pops = UnityEngine.Object.FindFirstObjectByType<WebParityMatchPopsController>();
            var cam = Camera.main;
            int me = driver.Session != null ? driver.Session.Current.totalScore : 0;
            int op = driver.Session != null ? driver.Session.OpponentScore : 0;
            int makes = driver.Session != null ? driver.Session.Makes : 0;
            double now = EditorApplication.timeSinceStartup;

            if (pops != null && !capturedPop && (pops.ActivePopCount > 0 || makes > lastMakes))
            {
                Capture(cam, camRig, outDir, "31-score-pop-formal-runtime.png", pops);
                capturedPop = true;
                AppendLog($"captured score pop makes={makes} me={me} op={op} activePops={(pops != null ? pops.ActivePopCount : 0)}");
            }

            if (pops != null && !capturedFinal && pops.IsFinalRunActive)
            {
                Capture(cam, camRig, outDir, "31-final-run-formal-runtime.png", pops);
                capturedFinal = true;
                AppendLog($"captured FINAL RUN me={me} op={op}");
            }

            bool reached = capturedFinal || Mathf.Max(me, op) >= WebParityMatchPopsController.FinalRunScoreMark;
            if (capturedFinal || (reached && pops != null && pops.IsFinalRunActive))
            {
                if (!capturedFinal && pops != null)
                {
                    Capture(cam, camRig, outDir, "31-final-run-formal-runtime.png", pops);
                    capturedFinal = true;
                }
                AppendLog($"battle close me={me} op={op} makes={makes} attempts={shotAttempts} pop={capturedPop} final={capturedFinal}");
                Finish(capturedPop && (capturedFinal || capturedCd3), outDir);
                return;
            }

            if (now > shootDeadlineAt || shotAttempts >= MaxShotAttempts)
            {
                AppendLog($"STOP shots attempts={shotAttempts} makes={makes} me={me} op={op} pop={capturedPop} final={capturedFinal}");
                Finish(capturedPop, outDir);
                return;
            }

            PumpShot(driver, commands, makes, now);
            lastMakes = Math.Max(lastMakes, makes);
            nextAt = EditorApplication.timeSinceStartup + 0.05;
        }

        private static void PumpShot(TrainingGymRackRushDriver driver, RackRushCommandAdapter commands, int makes, double now)
        {
            if (driver.Session == null) return;
            if (chargePhase == "idle")
            {
                if (!driver.Session.CanShoot) return;
                var cmd = commands.RequestBeginCharge();
                chargePhase = "charging";
                chargeStartedAt = now;
                shotAttempts++;
                return;
            }
            if (chargePhase == "charging")
            {
                if (now - chargeStartedAt < IdealChargeSeconds - 0.02) return;
                commands.RequestRelease();
                chargePhase = "flight";
                flightStartedAt = now;
                return;
            }
            if (chargePhase == "flight")
            {
                if (makes > lastMakes || now - flightStartedAt > 3.2)
                    chargePhase = "idle";
            }
        }

        private static void CaptureCloseup(Camera cam, TrainingGymCameraRig camRig, string outDir, VenuePresetKind kind)
        {
            Transform look = null;
            string file = $"01-{kind}-detail-formal-runtime.png";
            switch (kind)
            {
                case VenuePresetKind.ChristmasEve:
                    look = FindNamed("GRK34_WestieFurAndScarf") ?? FindNamed("GRK10_ChristmasWestie");
                    file = "01-ChristmasEve-westie-needles-detail.png";
                    break;
                case VenuePresetKind.WalkingCastle:
                    look = FindNamed("GRK34_CastleBadges") ?? FindNamed("GRK34_CastleLegPistons");
                    file = "01-WalkingCastle-legs-badge-detail.png";
                    break;
                case VenuePresetKind.Rainforest:
                    look = FindNamed("GRK11_RainforestButterflies");
                    file = "01-Rainforest-butterfly-beam-detail.png";
                    break;
                case VenuePresetKind.Indoor:
                    look = FindNamed("GRK34_IndoorWebBeams") ?? FindNamed("GRK06_IndoorLightShow");
                    file = "01-Indoor-lightshow-detail.png";
                    break;
                case VenuePresetKind.Theater90s:
                    look = FindNamed("GRK34_TheaterWebBeams") ?? FindNamed("GRK06_TheaterLightShow");
                    file = "01-Theater90s-lightshow-detail.png";
                    break;
            }
            if (cam == null) return;
            var prevPos = cam.transform.position;
            var prevRot = cam.transform.rotation;
            if (look != null)
            {
                Vector3 p = look.position;
                cam.transform.position = p + new Vector3(2.4f, 1.6f, 3.2f);
                cam.transform.LookAt(p + Vector3.up * 0.4f);
            }
            Capture(cam, null, outDir, file, null);
            cam.transform.position = prevPos;
            cam.transform.rotation = prevRot;
            if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
        }

        private static Transform FindNamed(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        private static void Capture(Camera cam, TrainingGymCameraRig camRig, string outDir, string file, WebParityMatchPopsController pops)
        {
            if (camRig != null) camRig.SetCameraPreset(GymCameraPreset.Match);
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                AppendLog("WARN no camera for " + file);
                return;
            }
            string path = Path.Combine(outDir, file);
            RenderTexture rt = null;
            Texture2D tex = null;
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                rt = new RenderTexture(720, 1280, 24, RenderTextureFormat.ARGB32);
                tex = new Texture2D(720, 1280, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 720, 1280), 0, 0);
                tex.Apply();
                if (pops != null) pops.CompositeOntoRgb(tex);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                var fi = new FileInfo(path);
                AppendLog($"shot {file} bytes={(fi.Exists ? fi.Length : 0)}");
            }
            catch (Exception ex)
            {
                AppendLog("Capture failed " + file + ": " + ex.Message);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (rt != null) rt.Release();
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void CollectBudget(VenuePresetKind kind, Camera cam)
        {
            int verts = 0;
            int particles = 0;
            var shaders = new HashSet<string>();
            var filters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] != null && filters[i].sharedMesh != null)
                    verts += filters[i].sharedMesh.vertexCount;
            }
            var skinned = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < skinned.Length; i++)
            {
                if (skinned[i] != null && skinned[i].sharedMesh != null)
                    verts += skinned[i].sharedMesh.vertexCount;
            }
            var ps = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i] != null) particles += ps[i].particleCount;
            }
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                var mats = renderers[i].sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && mats[m].shader != null)
                        shaders.Add(mats[m].shader.name);
                }
            }

            int setPass = -1;
            if (cam != null)
            {
                try { cam.Render(); }
                catch (Exception ex) { AppendLog("budget cam.Render: " + ex.Message); }
                try
                {
                    var typ = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.UnityStats");
                    var prop = typ != null ? typ.GetProperty("setPassCalls") : null;
                    if (prop != null) setPass = (int)prop.GetValue(null);
                }
                catch (Exception ex)
                {
                    AppendLog("setPassCalls unavailable: " + ex.Message);
                }
            }

            BudgetTsv.AppendLine($"{kind}\t{verts}\t{particles}\t{setPass}\t{shaders.Count}\tEditor formal-open stand-in; not device FPS");
            AppendLog($"budget {kind} verts={verts} particles={particles} setPass={setPass} shaders={shaders.Count}");
        }

        private static void AppendLog(string line)
        {
            string stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
            LiveLog.AppendLine(stamped);
            Debug.Log("[PackB3] " + line);
            try
            {
                string outDir = Path.Combine(RepoRoot(), OutRel);
                Directory.CreateDirectory(outDir);
                File.AppendAllText(Path.Combine(outDir, "live.log"), stamped + "\n");
            }
            catch
            {
                // ignore log IO during domain reload
            }
        }

        private static void Finish(bool ok, string outDir)
        {
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;

            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, BudgetName), BudgetTsv.ToString(), Encoding.UTF8);

            var summary = new StringBuilder();
            summary.AppendLine("# Pack B3 flagship polish + GRK-31 formal capture — result");
            summary.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            summary.AppendLine($"ok={ok}");
            summary.AppendLine($"countdown 3/2/1/GO = {capturedCd3}/{capturedCd2}/{capturedCd1}/{capturedGo}");
            summary.AppendLine($"scorePop={capturedPop} finalRun={capturedFinal} attempts={shotAttempts}");
            summary.AppendLine("experience: 待复核");
            summary.AppendLine("budget: Editor formal-open vertex/particle/SetPass/shader counts; 未测真机 FPS");
            summary.AppendLine("path: FORMAL_RUNTIME_PATH; no ForceShow / SetShotProgress / ApplyScoreProgression");
            summary.AppendLine();
            summary.AppendLine("## live log");
            summary.Append(LiveLog);
            File.WriteAllText(Path.Combine(outDir, ReportName), summary.ToString(), Encoding.UTF8);

            if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();

            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
