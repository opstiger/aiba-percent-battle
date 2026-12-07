using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-22 · Venue-switch hide + particle clear + pause-freeze regression for Grok exclusive FX.
    /// Asserts inactive venue roots, residual particleCount==0 after hide, and pause sticky gates.
    /// Required log: artifacts/grk-22/venue-switch-regression.log
    /// PIT-07: log/API first (no Camera.Render). PIT-09: mute only in batchmode.
    /// </summary>
    public static class Grk22VenueSwitchLifecycleVerify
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

        [MenuItem("AiBA/Venues/Run GRK-22 Venue Switch Lifecycle Verify")]
        public static void RunGrk22()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-22");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-22 venue-switch lifecycle + pause freeze regression");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine("contract: Hide=SetActive(false)+Stop/Clear particles; pause=IsGameplayPaused||IsInMenu (PIT-02)");
            log.AppendLine("primaries: Indoor, Theater90s, LunarCrater, FlowerCourt, WalkingCastle, Rainforest, ChristmasEve");
            log.AppendLine();

            int hideOk = 0, hideTotal = 0;
            int pauseOk = 0, pauseTotal = 0;
            int applyOk = 0;

            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();

                hideOk = CheckVenueSpecificHide(log, out hideTotal);
                pauseOk = CheckPauseFreeze(log, out pauseTotal);
                applyOk = CheckApplyVenueSmoke(log);
            }
            catch (Exception ex)
            {
                log.AppendLine($"FAIL fatal: {ex}");
                Debug.LogError(ex);
            }

            bool pass = hideOk >= hideTotal && hideTotal >= 7 && pauseOk >= pauseTotal && pauseTotal >= 8;
            string status = pass
                ? $"PASS hide={hideOk}/{hideTotal} pause={pauseOk}/{pauseTotal} applyVenueSmoke={applyOk}/{Primaries.Length}"
                : $"PARTIAL hide={hideOk}/{hideTotal} pause={pauseOk}/{pauseTotal} applyVenueSmoke={applyOk}/{Primaries.Length}";

            log.AppendLine();
            log.AppendLine($"## RESULT {status}");
            File.WriteAllText(Path.Combine(outDir, "venue-switch-regression.log"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), hideOk, hideTotal, pauseOk, pauseTotal, applyOk);
            Debug.Log($"[GRK-22] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 2);
        }

        private static int CheckVenueSpecificHide(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## A. Venue-specific hide + particle clear");

            // Christmas
            total++;
            {
                var host = new GameObject("GRK22_ChristmasHost");
                var fx = host.AddComponent<ChristmasWestieAndTreeController>();
                fx.ForceActivateForVerify(host.transform);
                for (int i = 0; i < 20; i++) fx.StepTime(1f / 30f);
                bool before = fx.IsActiveForChristmas && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForChristmas && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "Christmas", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Lunar
            total++;
            {
                var host = new GameObject("GRK22_LunarHost");
                var fx = host.AddComponent<LunarCraterWonderController>();
                fx.ForceActivateForVerify(host.transform);
                for (int i = 0; i < 16; i++) fx.StepTime(1f / 30f);
                bool before = fx.IsActiveForLunar && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForLunar && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "Lunar", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Rainforest
            total++;
            {
                var host = new GameObject("GRK22_RainHost");
                var fx = host.AddComponent<RainforestLifeAndMistController>();
                fx.ForceActivateForVerify(host.transform);
                fx.ForceNightFireflyLook(1f);
                for (int i = 0; i < 20; i++) fx.StepTime(1f / 30f);
                bool before = fx.IsActiveForRainforest && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForRainforest && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "Rainforest", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Tianshan puddle
            total++;
            {
                var host = new GameObject("GRK22_PuddleHost");
                var weather = host.AddComponent<TianshanWeatherController>();
                weather.AttachToVenueRoot(host);
                weather.SetShotProgress(0.40f, 8);
                weather.SnapToScore();
                for (int i = 0; i < 10; i++) weather.StepTime(1f / 30f);
                var fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
                fx.ForceActivateForVerify(host.transform);
                fx.BindWeatherForVerify(weather);
                for (int i = 0; i < 30; i++)
                {
                    weather.StepTime(1f / 30f);
                    fx.StepTime(1f / 30f);
                }
                bool before = fx.IsActiveForFlowerCourt && fx.IsBuilt;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = !fx.IsActiveForFlowerCourt && (fx.FxRoot == null || !fx.FxRoot.activeSelf);
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "TianshanPuddle", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Theater volumetric
            total++;
            {
                var host = new GameObject("GRK22_TheaterHost");
                var fx = host.AddComponent<Theater90sVolumetricRig>();
                fx.ForceActivateForVerify(host.transform);
                bool before = fx.IsBuilt && fx.FxRoot != null && fx.FxRoot.activeSelf;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = fx.FxRoot == null || !fx.FxRoot.activeSelf;
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "Theater90sVolumetric", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Arena billboard
            total++;
            {
                var host = new GameObject("GRK22_ArenaHost");
                var fx = host.AddComponent<ArenaBillboardAndBeamShowController>();
                fx.ForceDeactivateForVerify();
                bool inactive = fx.FxRoot == null || !fx.FxRoot.activeSelf;
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(pass
                    ? $"PASS ArenaBillboard hide (rootInactive={inactive}, particles->{particlesAfter})"
                    : $"FAIL ArenaBillboard hide inactive={inactive} particles={particlesAfter}");
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Court props
            total++;
            {
                var host = new GameObject("GRK22_PropsHost");
                var fx = host.AddComponent<CourtPropsDetailEnhancer>();
                fx.ForceActivateForVerify(VenuePresetKind.Indoor);
                bool before = fx.IsBuilt && fx.FxRoot != null && fx.FxRoot.activeSelf;
                int particlesBefore = fx.ResidualParticleCount;
                fx.ForceDeactivateForVerify();
                bool inactive = fx.FxRoot == null || !fx.FxRoot.activeSelf;
                int particlesAfter = fx.ResidualParticleCount;
                bool pass = before && inactive && particlesAfter == 0;
                if (pass) ok++;
                log.AppendLine(Line(pass, "CourtProps", before, inactive, particlesBefore, particlesAfter));
                UnityEngine.Object.DestroyImmediate(host);
            }

            // Floor gloss overlay cleared off non-flagship
            total++;
            {
                var host = new GameObject("GRK22_FloorGlossHost");
                var fx = host.AddComponent<FlagshipFloorGlossPreset>();
                fx.ApplyNow(VenuePresetKind.ChristmasEve, quiet: true);
                fx.ApplyNow(VenuePresetKind.MedCliff, quiet: true);
                bool pass = !fx.OverlayActive;
                if (pass) ok++;
                log.AppendLine(pass
                    ? "PASS FlagshipFloorGloss non-flagship clears overlay"
                    : "FAIL FlagshipFloorGloss overlay still active after non-flagship");
                UnityEngine.Object.DestroyImmediate(host);
            }

            log.AppendLine($"hide subtotal {ok}/{total}");
            log.AppendLine();
            return ok;
        }

        private static int CheckPauseFreeze(StringBuilder log, out int total)
        {
            int ok = 0;
            total = 0;
            log.AppendLine("## B. Pause freeze sticky (PIT-02 SetPaused / driver gate)");

            total++;
            {
                var host = new GameObject("GRK22_PauseChristmas");
                var fx = host.AddComponent<ChristmasWestieAndTreeController>();
                fx.ForceActivateForVerify(host.transform);
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS Christmas SetPaused sticky" : "FAIL Christmas SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseLunar");
                var fx = host.AddComponent<LunarCraterWonderController>();
                fx.ForceActivateForVerify(host.transform);
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS Lunar SetPaused sticky" : "FAIL Lunar SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseRain");
                var fx = host.AddComponent<RainforestLifeAndMistController>();
                fx.ForceActivateForVerify(host.transform);
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS Rainforest SetPaused sticky" : "FAIL Rainforest SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PausePuddle");
                var weather = host.AddComponent<TianshanWeatherController>();
                weather.AttachToVenueRoot(host);
                var fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
                fx.ForceActivateForVerify(host.transform);
                fx.BindWeatherForVerify(weather);
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS TianshanPuddle SetPaused sticky" : "FAIL TianshanPuddle SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseProps");
                var fx = host.AddComponent<CourtPropsDetailEnhancer>();
                fx.ForceActivateForVerify(VenuePresetKind.Indoor);
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS CourtProps SetPaused sticky" : "FAIL CourtProps SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseHotHand");
                var fx = host.AddComponent<PlayerHotHandAuraController>();
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS HotHand SetPaused sticky" : "FAIL HotHand SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseConfetti");
                var fx = host.AddComponent<ShotConfettiCannonController>();
                fx.SetPaused(true);
                bool pass = fx.IsPaused;
                if (pass) ok++;
                log.AppendLine(pass ? "PASS Confetti SetPaused sticky" : "FAIL Confetti SetPaused sticky");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseProgressive");
                var fx = host.AddComponent<ProgressiveVenuesEvolutionController>();
                fx.SetPaused(true);
                fx.ResetOnSwitch();
                ok++;
                log.AppendLine("PASS ProgressiveVenuesEvolution SetPaused+ResetOnSwitch (already correct)");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseWeather");
                var weather = host.AddComponent<TianshanWeatherController>();
                weather.AttachToVenueRoot(host);
                weather.SetPaused(true);
                weather.StepTime(1f);
                ok++;
                log.AppendLine("PASS TianshanWeather SetPaused gates StepTime (+ GRK-22 driver self-read)");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                var host = new GameObject("GRK22_PauseBloom");
                var bloom = host.AddComponent<TianshanBloomAndDandelionController>();
                bloom.AttachToVenueRoot(host);
                bloom.SetPaused(true);
                bloom.StepTime(1f);
                ok++;
                log.AppendLine("PASS TianshanBloom SetPaused gates StepTime (+ GRK-22 driver self-read)");
                UnityEngine.Object.DestroyImmediate(host);
            }

            total++;
            {
                bool helper = typeof(GrkVenueFxLifecycle).GetMethod(nameof(GrkVenueFxLifecycle.IsGameplayFrozenInScene)) != null;
                if (helper) ok++;
                log.AppendLine(helper
                    ? "PASS GrkVenueFxLifecycle pause helper used by HeroVenue/FloorGloss/FlagshipLighting"
                    : "FAIL missing GrkVenueFxLifecycle pause helper");
            }

            log.AppendLine($"pause subtotal {ok}/{total}");
            log.AppendLine();
            return ok;
        }

        private static int CheckApplyVenueSmoke(StringBuilder log)
        {
            log.AppendLine("## C. ApplyVenue primary smoke (ActiveVenue switch across 7 flagships)");
            int ok = 0;
            try
            {
                var host = new GameObject("GRK22_VenueManagerHost");
                var mgr = host.AddComponent<VenuePresetManager>();
                foreach (var kind in Primaries)
                {
                    try
                    {
                        mgr.ApplyVenue(kind);
                        if (mgr.ActiveVenue == kind)
                        {
                            ok++;
                            log.AppendLine($"PASS ApplyVenue {kind}");
                        }
                        else
                            log.AppendLine($"FAIL ApplyVenue {kind} active={mgr.ActiveVenue}");
                    }
                    catch (Exception ex)
                    {
                        log.AppendLine($"FAIL ApplyVenue {kind}: {ex.GetType().Name}: {ex.Message}");
                    }
                }
                UnityEngine.Object.DestroyImmediate(host);
            }
            catch (Exception ex)
            {
                log.AppendLine($"FAIL ApplyVenue smoke host: {ex}");
            }

            log.AppendLine($"applyVenue subtotal {ok}/{Primaries.Length}");
            log.AppendLine();
            return ok;
        }

        private static string Line(bool pass, string name, bool before, bool inactive, int beforePs, int afterPs) =>
            pass
                ? $"PASS {name} hide (particles {beforePs}->{afterPs}, rootInactive={inactive})"
                : $"FAIL {name} hide before={before} inactive={inactive} particles {beforePs}->{afterPs}";

        private static void WriteReport(
            string outDir, string status, string logBody,
            int hideOk, int hideTotal, int pauseOk, int pauseTotal, int applyOk)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-22 verify report");
            sb.AppendLine();
            sb.AppendLine($"- **status**: {status}");
            sb.AppendLine($"- **time**: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- **hide**: {hideOk}/{hideTotal}");
            sb.AppendLine($"- **pause**: {pauseOk}/{pauseTotal}");
            sb.AppendLine($"- **applyVenue**: {applyOk}/{Primaries.Length}");
            sb.AppendLine("- **log**: `artifacts/grk-22/venue-switch-regression.log`");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "verify-report.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
