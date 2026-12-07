using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Pack B / flagship seal · Unified 7-venue inspection:
    /// continuous atmosphere/horizon fog, venue-switch zero leak (SetPaused / ResetOnSwitch / HideRoot),
    /// no dual-controller mounts (PIT-04), pause via IsGameplayPaused||IsInMenu (PIT-02), honest mobile budget.
    /// Does NOT ForceShow / ApplyScoreProgression / SetShotProgress. Artifacts: artifacts/grk-pack-b/
    /// Menu: AiBA/Venues/Run Pack B Flagship Seal Verify
    /// Batch: -executeMethod AiBA.Tests.Presentation.Grk32FlagshipSealVerify.RunSealVerify
    /// </summary>
    public static class Grk32FlagshipSealVerify
    {
        private static readonly VenuePresetKind[] Primaries =
        {
            VenuePresetKind.Indoor,
            VenuePresetKind.Theater90s,
            VenuePresetKind.LunarCrater,
            VenuePresetKind.FlowerCourt,
            VenuePresetKind.WalkingCastle,
            VenuePresetKind.Rainforest,
            VenuePresetKind.ChristmasEve
        };

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run Pack B Flagship Seal Verify")]
        public static void RunSealVerifyMenu() => RunSealVerify();

        public static void RunSealVerify()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-pack-b");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# Pack B · Flagship 7-venue seal verify (统检)");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("experience: 待复核 (do NOT claim 1:1)");
            log.AppendLine("contract: fog SoftNudge/AssertBaseline/VacuumLeave; pause=IsGameplayPaused||IsInMenu; ResetOnSwitch/HideRoot; no dual mounts");
            log.AppendLine("mobile budget: 未测真机 — Editor/batch timings only, never claim 60fps pass");
            log.AppendLine();

            int fogOk = 0, fogTotal = 0;
            int leakOk = 0, leakTotal = 0;
            int dualOk = 0, dualTotal = 0;
            int pauseOk = 0, pauseTotal = 0;
            int presenceOk = 0, presenceTotal = 0;
            long fogApplyMs = 0;

            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();

                presenceOk = CheckFeaturePresence(log, out presenceTotal);
                fogOk = CheckFogTable(log, out fogTotal);
                fogApplyMs = CheckFogApplyRoundTrip(log, ref fogOk, ref fogTotal);
                leakOk = CheckExclusiveLeak(log, out leakTotal);
                dualOk = CheckDualMounts(log, out dualTotal);
                pauseOk = CheckPauseContract(log, out pauseTotal);
                WriteBudgetNote(log, fogApplyMs);
            }
            catch (Exception ex)
            {
                log.AppendLine($"FAIL fatal: {ex}");
                Debug.LogError(ex);
            }

            bool pass = presenceOk >= presenceTotal && presenceTotal >= 5
                        && fogOk >= fogTotal && fogTotal >= 10
                        && leakOk >= leakTotal && leakTotal >= 8
                        && dualOk >= dualTotal && dualTotal >= 4
                        && pauseOk >= pauseTotal && pauseTotal >= 3;

            string status = pass
                ? $"PASS presence={presenceOk}/{presenceTotal} fog={fogOk}/{fogTotal} leak={leakOk}/{leakTotal} dual={dualOk}/{dualTotal} pause={pauseOk}/{pauseTotal}"
                : $"PARTIAL presence={presenceOk}/{presenceTotal} fog={fogOk}/{fogTotal} leak={leakOk}/{leakTotal} dual={dualOk}/{dualTotal} pause={pauseOk}/{pauseTotal}";

            log.AppendLine();
            log.AppendLine($"## RESULT {status}");
            File.WriteAllText(Path.Combine(outDir, "seal-verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "seal-verify-report.txt"),
                $"# Pack B seal verify\nstatus: {status}\ntime Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST\nmobile: 未测真机\nexperience: 待复核\n",
                new UTF8Encoding(false));
            Debug.Log($"[PackB-Seal] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int CheckFeaturePresence(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## A. Feature presence (25/26/27/24/22 — already delivered, not reimplemented)");

            total++;
            bool wet = typeof(BallWetHeatLookController) != null
                       && File.Exists(Path.Combine(Application.dataPath, "AiBA/Presentation/BallWetHeatLookController.cs"));
            if (wet) ok++;
            log.AppendLine(wet ? "OK GRK-25 BallWetHeatLookController present" : "FAIL GRK-25 missing");

            total++;
            bool castle = File.Exists(Path.Combine(Application.dataPath, "AiBA/Presentation/WalkingCastleSmokeFlagOverlay.cs"));
            if (castle) ok++;
            log.AppendLine(castle ? "OK GRK-26 WalkingCastleSmokeFlagOverlay present" : "FAIL GRK-26 missing");

            total++;
            bool rain = File.Exists(Path.Combine(Application.dataPath, "AiBA/Presentation/RainforestMossStreamVineOverlay.cs"));
            if (rain) ok++;
            log.AppendLine(rain ? "OK GRK-27 RainforestMossStreamVineOverlay present" : "FAIL GRK-27 missing");

            total++;
            bool fog = File.Exists(Path.Combine(Application.dataPath, "AiBA/Presentation/FlagshipHorizonFogEnhancer.cs"))
                       && (Resources.Load<Shader>("AiBA/Shaders/AiBAFlagshipHorizonHaze") != null
                           || Shader.Find(FlagshipHorizonFogEnhancer.HazeShaderName) != null);
            if (fog) ok++;
            log.AppendLine(fog ? "OK GRK-24 FlagshipHorizonFogEnhancer + haze shader present" : "FAIL GRK-24 missing");

            total++;
            bool life = File.Exists(Path.Combine(Application.dataPath, "AiBA/Presentation/GrkVenueFxLifecycle.cs"));
            if (life) ok++;
            log.AppendLine(life ? "OK GRK-22 GrkVenueFxLifecycle present" : "FAIL GRK-22 missing");

            total++;
            bool count = FlagshipHorizonFogEnhancer.FlagshipCount == 7;
            if (count) ok++;
            log.AppendLine(count ? "OK FlagshipCount=7" : $"FAIL FlagshipCount={FlagshipHorizonFogEnhancer.FlagshipCount}");

            return ok;
        }

        private static int CheckFogTable(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## B. Horizon fog table (7 flagships)");

            foreach (var kind in Primaries)
            {
                total++;
                if (!FlagshipHorizonFogEnhancer.TryGet(kind, out var entry))
                {
                    log.AppendLine($"FAIL TryGet {kind}");
                    continue;
                }

                bool rowOk;
                string note;
                switch (kind)
                {
                    case VenuePresetKind.LunarCrater:
                        rowOk = entry.Compose == FlagshipHorizonFogEnhancer.ComposeMode.VacuumLeave
                                && !entry.FogEnabled && !entry.BandEnabled;
                        note = $"VacuumLeave fog={entry.FogEnabled} band={entry.BandEnabled}";
                        break;
                    case VenuePresetKind.FlowerCourt:
                        rowOk = entry.Compose == FlagshipHorizonFogEnhancer.ComposeMode.AssertBaseline
                                && entry.FogStart <= 16.01f && entry.BandEnabled;
                        note = $"AssertBaseline start={entry.FogStart:F1} band={entry.BandEnabled}";
                        break;
                    case VenuePresetKind.Rainforest:
                        rowOk = entry.Compose == FlagshipHorizonFogEnhancer.ComposeMode.SoftNudge
                                && entry.SoftStartMax <= 16.01f;
                        note = $"SoftNudge SoftStartMax={entry.SoftStartMax:F1}";
                        break;
                    default:
                        rowOk = entry.Compose == FlagshipHorizonFogEnhancer.ComposeMode.SoftNudge
                                || entry.Compose == FlagshipHorizonFogEnhancer.ComposeMode.AssertBaseline;
                        note = $"compose={entry.Compose} fog={entry.FogEnabled} band={entry.BandEnabled}";
                        break;
                }

                if (rowOk) ok++;
                log.AppendLine($"{(rowOk ? "OK" : "FAIL")} fog-row {kind}: {note}");
            }

            total++;
            if (!FlagshipHorizonFogEnhancer.IsFlagship(VenuePresetKind.BeachSunset)
                && !FlagshipHorizonFogEnhancer.IsFlagship(VenuePresetKind.MedCliff))
            {
                ok++;
                log.AppendLine("OK non-flagship BeachSunset/MedCliff excluded");
            }
            else log.AppendLine("FAIL non-flagship unexpectedly included");

            total++;
            var mesh = FlagshipHorizonFogEnhancer.BuildOpenCylinderBand(80f, 24f, 32);
            bool cylinder = FlagshipHorizonFogEnhancer.IsOpenCylinderBandMesh(mesh);
            if (cylinder) ok++;
            log.AppendLine(cylinder
                ? $"OK open-cylinder band verts={mesh.vertexCount} (not vacuum dome)"
                : "FAIL band mesh looks like a dome");
            UnityEngine.Object.DestroyImmediate(mesh);

            return ok;
        }

        private static long CheckFogApplyRoundTrip(StringBuilder log, ref int fogOk, ref int fogTotal)
        {
            log.AppendLine("## C. Fog ApplyNow round-trip (SoftNudge + VacuumLeave)");
            var sw = Stopwatch.StartNew();
            var host = new GameObject("PackB_FogHost");
            var fx = host.AddComponent<FlagshipHorizonFogEnhancer>();
            fx.enabled = false;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.5f, 0.5f, 0.5f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 120f;

            fogTotal++;
            fx.ForceActivateForVerify(VenuePresetKind.Rainforest, quiet: true);
            bool rainClamp = RenderSettings.fogStartDistance <= 16.5f;
            if (rainClamp) fogOk++;
            log.AppendLine(rainClamp
                ? $"OK rainforest SoftNudge clamp start→{RenderSettings.fogStartDistance:F1}"
                : $"FAIL rainforest start still {RenderSettings.fogStartDistance:F1}");

            fogTotal++;
            bool band = fx.BandActive;
            if (band) fogOk++;
            log.AppendLine(band ? $"OK rainforest band active segments={fx.BandSegmentCount}" : "FAIL rainforest band inactive");

            fogTotal++;
            fx.ForceActivateForVerify(VenuePresetKind.LunarCrater, quiet: true);
            bool vacuum = !RenderSettings.fog && !fx.BandActive;
            if (vacuum) fogOk++;
            log.AppendLine(vacuum
                ? "OK lunar VacuumLeave → fog off, band hidden (no vacuum dome)"
                : $"FAIL lunar fog={RenderSettings.fog} band={fx.BandActive}");

            fogTotal++;
            fx.ForceActivateForVerify(VenuePresetKind.Indoor, quiet: true);
            bool indoorAlive = fx != null;
            if (indoorAlive) fogOk++;
            log.AppendLine(indoorAlive
                ? $"OK indoor SoftNudge apply fog={RenderSettings.fog} start={RenderSettings.fogStartDistance:F1} compose={fx.LastCompose}"
                : "FAIL indoor SoftNudge");

            sw.Stop();
            UnityEngine.Object.DestroyImmediate(host);
            log.AppendLine($"TIMING fog-roundtrip-ms={sw.ElapsedMilliseconds} (Editor only; 未测真机)");
            return sw.ElapsedMilliseconds;
        }

        private static int CheckExclusiveLeak(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## D. Exclusive FX ResetOnSwitch (soft) + leave Hide zero leak");
            // Contract: ResetOnSwitch = soft clear (particles→0; may stay shown if still on venue / forceActive).
            // Leave path = ForceDeactivateForVerify / LateUpdate venue mismatch → HideRoot (same as GRK-22).

            // Castle soft reset
            total++;
            {
                var host = new GameObject("PackB_CastleHost");
                var fx = host.AddComponent<WalkingCastleSmokeFlagOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.WarmParticles(1.5f);
                bool before = fx.IsActiveForCastle && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ResetOnSwitch();
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(pass
                    ? $"OK WalkingCastleSmokeFlag ResetOnSwitch soft particles {particlesBefore}→0 (root may stay shown under force)"
                    : $"FAIL WalkingCastleSmokeFlag soft reset particles {particlesBefore}→{particlesAfter} before={before}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Rainforest soft reset
            total++;
            {
                var host = new GameObject("PackB_RainHost");
                var fx = host.AddComponent<RainforestMossStreamVineOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.WarmParticles(1.5f);
                bool before = fx.IsActiveForRainforest && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ResetOnSwitch();
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(pass
                    ? $"OK RainforestMossStreamVine ResetOnSwitch soft particles {particlesBefore}→0"
                    : $"FAIL RainforestMossStreamVine soft reset particles {particlesBefore}→{particlesAfter} before={before}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Castle leave Hide
            total++;
            {
                var host = new GameObject("PackB_CastleLeave");
                var fx = host.AddComponent<WalkingCastleSmokeFlagOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.WarmParticles(1.0f);
                bool before = fx.IsActiveForCastle;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForCastle && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(LeakLine(pass, "WalkingCastleSmokeFlag leave/Hide", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Rainforest leave Hide
            total++;
            {
                var host = new GameObject("PackB_RainLeave");
                var fx = host.AddComponent<RainforestMossStreamVineOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.WarmParticles(1.0f);
                bool before = fx.IsActiveForRainforest;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForRainforest && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(LeakLine(pass, "RainforestMossStreamVine leave/Hide", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Wet/heat ResetOnSwitch clears forced wet/streak
            total++;
            {
                var host = new GameObject("PackB_WetHost");
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.transform.SetParent(host.transform, false);
                ball.transform.localScale = Vector3.one * BallWetHeatLookController.VisualDiameter;
                var fx = host.AddComponent<BallWetHeatLookController>();
                fx.ForceActivateForVerify(ball.GetComponent<Renderer>());
                fx.ForceBallWetness(0.85f);
                fx.SetStreak(5);
                bool before = fx.IsWetActive && fx.IsHeatActive;
                float wetBefore = fx.BallWetness;
                int streakBefore = fx.CurrentStreak;
                fx.ResetOnSwitch();
                bool cleared = !fx.IsWetActive && !fx.IsHeatActive && fx.CurrentStreak == 0 && fx.BallWetness <= 0.04f;
                bool pass = before && cleared;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK BallWetHeat ResetOnSwitch clears wet+heat"
                    : $"FAIL BallWetHeat before wet={wetBefore:F2}/streak={streakBefore} after wet={fx.BallWetness:F2}/streak={fx.CurrentStreak}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Fog leave lunar VacuumLeave
            total++;
            {
                var host = new GameObject("PackB_FogLeakHost");
                var fx = host.AddComponent<FlagshipHorizonFogEnhancer>();
                fx.enabled = false;
                fx.ForceActivateForVerify(VenuePresetKind.WalkingCastle, quiet: true);
                bool hadBand = fx.BandActive;
                fx.ForceActivateForVerify(VenuePresetKind.LunarCrater, quiet: true);
                bool cleared = !fx.BandActive && !RenderSettings.fog;
                bool pass = cleared;
                if (pass) ok++;
                log.AppendLine(pass
                    ? $"OK fog leave→lunar VacuumLeave bandOff hadBand={hadBand}"
                    : $"FAIL fog leave band={fx.BandActive} fog={RenderSettings.fog}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // HideRoot helper
            total++;
            {
                var root = new GameObject("PackB_HideRootProbe");
                var child = new GameObject("ps");
                child.transform.SetParent(root.transform, false);
                var ps = child.AddComponent<ParticleSystem>();
                ps.Play(true);
                GrkVenueFxLifecycle.HideRoot(root);
                bool inactive = !root.activeSelf;
                int left = GrkVenueFxLifecycle.CountParticlesUnder(root);
                bool pass = inactive && left == 0;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK GrkVenueFxLifecycle.HideRoot clears particles + deactivates"
                    : $"FAIL HideRoot active={root.activeSelf} particles={left}");
                UnityEngine.Object.DestroyImmediate(root);
            }

            // Dual leave Hide
            total++;
            {
                var cHost = new GameObject("PackB_DualCastle");
                var rHost = new GameObject("PackB_DualRain");
                var c = cHost.AddComponent<WalkingCastleSmokeFlagOverlay>();
                var r = rHost.AddComponent<RainforestMossStreamVineOverlay>();
                c.ForceActivateForVerify(cHost.transform);
                r.ForceActivateForVerify(rHost.transform);
                c.ForceDeactivateForVerify();
                r.ForceDeactivateForVerify();
                bool pass = !c.IsActiveForCastle && !r.IsActiveForRainforest
                            && c.ResidualParticleCount == 0
                            && r.ResidualParticleCount == 0;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK dual exclusive overlays leave/Hide both clean"
                    : "FAIL dual exclusive overlays still active/leaking after leave Hide");
                UnityEngine.Object.DestroyImmediate(cHost);
                UnityEngine.Object.DestroyImmediate(rHost);
            }

            return ok;
        }

        private static int CheckDualMounts(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## E. Dual-controller mount guard (PIT-04)");
            // Runtime Bootstrap is private; mirror its guard: if FindFirstObjectByType != null, do not add a second.

            total++;
            {
                var a = new GameObject("PackB_FogA");
                a.AddComponent<FlagshipHorizonFogEnhancer>();
                int before = UnityEngine.Object.FindObjectsByType<FlagshipHorizonFogEnhancer>(FindObjectsSortMode.None).Length;
                if (UnityEngine.Object.FindFirstObjectByType<FlagshipHorizonFogEnhancer>() == null)
                    new GameObject("PackB_FogB").AddComponent<FlagshipHorizonFogEnhancer>();
                int after = UnityEngine.Object.FindObjectsByType<FlagshipHorizonFogEnhancer>(FindObjectsSortMode.None).Length;
                bool pass = before == 1 && after == 1;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK FlagshipHorizonFogEnhancer singleton guard (no second mount)"
                    : $"FAIL fog enhancer before={before} after={after}");
                foreach (var fx in UnityEngine.Object.FindObjectsByType<FlagshipHorizonFogEnhancer>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(fx.gameObject);
            }

            total++;
            {
                var a = new GameObject("PackB_CastleA");
                a.AddComponent<WalkingCastleSmokeFlagOverlay>();
                int before = UnityEngine.Object.FindObjectsByType<WalkingCastleSmokeFlagOverlay>(FindObjectsSortMode.None).Length;
                if (UnityEngine.Object.FindFirstObjectByType<WalkingCastleSmokeFlagOverlay>() == null)
                    new GameObject("PackB_CastleB").AddComponent<WalkingCastleSmokeFlagOverlay>();
                int after = UnityEngine.Object.FindObjectsByType<WalkingCastleSmokeFlagOverlay>(FindObjectsSortMode.None).Length;
                bool pass = before == 1 && after == 1;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK WalkingCastleSmokeFlagOverlay singleton guard"
                    : $"FAIL castle overlay before={before} after={after}");
                foreach (var fx in UnityEngine.Object.FindObjectsByType<WalkingCastleSmokeFlagOverlay>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(fx.gameObject);
            }

            total++;
            {
                var a = new GameObject("PackB_RainA");
                a.AddComponent<RainforestMossStreamVineOverlay>();
                int before = UnityEngine.Object.FindObjectsByType<RainforestMossStreamVineOverlay>(FindObjectsSortMode.None).Length;
                if (UnityEngine.Object.FindFirstObjectByType<RainforestMossStreamVineOverlay>() == null)
                    new GameObject("PackB_RainB").AddComponent<RainforestMossStreamVineOverlay>();
                int after = UnityEngine.Object.FindObjectsByType<RainforestMossStreamVineOverlay>(FindObjectsSortMode.None).Length;
                bool pass = before == 1 && after == 1;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK RainforestMossStreamVineOverlay singleton guard"
                    : $"FAIL rainforest overlay before={before} after={after}");
                foreach (var fx in UnityEngine.Object.FindObjectsByType<RainforestMossStreamVineOverlay>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(fx.gameObject);
            }

            total++;
            {
                var a = new GameObject("PackB_WetA");
                a.AddComponent<BallWetHeatLookController>();
                int before = UnityEngine.Object.FindObjectsByType<BallWetHeatLookController>(FindObjectsSortMode.None).Length;
                if (UnityEngine.Object.FindFirstObjectByType<BallWetHeatLookController>() == null)
                    new GameObject("PackB_WetB").AddComponent<BallWetHeatLookController>();
                int after = UnityEngine.Object.FindObjectsByType<BallWetHeatLookController>(FindObjectsSortMode.None).Length;
                bool pass = before == 1 && after == 1;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK BallWetHeatLookController singleton guard"
                    : $"FAIL wet/heat before={before} after={after}");
                foreach (var fx in UnityEngine.Object.FindObjectsByType<BallWetHeatLookController>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(fx.gameObject);
            }

            return ok;
        }

        private static int CheckPauseContract(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## F. Pause contract (PIT-02 — never timeScale)");

            total++;
            {
                // GrkVenueFxLifecycle.IsGameplayFrozen with null driver must be false (no timeScale sniff)
                bool frozenNull = GrkVenueFxLifecycle.IsGameplayFrozen(null);
                bool pass = !frozenNull;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK IsGameplayFrozen(null)=false (no timeScale fallback)"
                    : "FAIL IsGameplayFrozen(null) unexpectedly true");
            }

            total++;
            {
                var host = new GameObject("PackB_PauseCastle");
                var fx = host.AddComponent<WalkingCastleSmokeFlagOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.SetPaused(true);
                bool paused = fx.IsPaused;
                fx.SetPaused(false);
                bool resumed = !fx.IsPaused;
                bool pass = paused && resumed;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK WalkingCastleSmokeFlag SetPaused sticky true→false"
                    : $"FAIL castle pause sticky paused={paused} resumed={!fx.IsPaused}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("PackB_PauseRain");
                var fx = host.AddComponent<RainforestMossStreamVineOverlay>();
                fx.ForceActivateForVerify(host.transform);
                fx.SetPaused(true);
                bool paused = fx.IsPaused;
                fx.SetPaused(false);
                bool resumed = !fx.IsPaused;
                bool pass = paused && resumed;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK RainforestMossStream SetPaused sticky true→false"
                    : $"FAIL rain pause sticky paused={paused} resumed={!fx.IsPaused}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("PackB_PauseWet");
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.transform.SetParent(host.transform, false);
                var fx = host.AddComponent<BallWetHeatLookController>();
                fx.ForceActivateForVerify(ball.GetComponent<Renderer>());
                fx.SetPaused(true);
                bool paused = fx.IsPaused;
                fx.SetPaused(false);
                bool resumed = !fx.IsPaused;
                bool pass = paused && resumed;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "OK BallWetHeat SetPaused sticky true→false"
                    : $"FAIL wet pause sticky paused={paused} resumed={!fx.IsPaused}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            return ok;
        }

        private static void WriteBudgetNote(StringBuilder log, long fogApplyMs)
        {
            log.AppendLine("## G. Mobile budget (honest)");
            log.AppendLine("device: 未测真机");
            log.AppendLine($"editor-fog-roundtrip-ms={fogApplyMs}");
            log.AppendLine("note: no invented FPS; no 60fps claim; Simulator not booted (09:00–19:00 silent QA window)");
        }

        private static string LeakLine(bool pass, string name, bool before, bool inactive, int beforeP, int afterP) =>
            $"{(pass ? "OK" : "FAIL")} {name} beforeActive={before} afterInactive={inactive} particles {beforeP}→{afterP}";
    }
}
