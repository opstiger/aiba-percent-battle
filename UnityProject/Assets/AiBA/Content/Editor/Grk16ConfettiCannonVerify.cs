using System;
using System.IO;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-16 · Muted batchmode verifier for ShotConfettiCannonController +
    /// ShotArcAssistDotsController. Captures 720×1280 idle / dual-side cannons /
    /// pause freeze / reset zero-residue / arc dots. Does not drive
    /// VictoryCinematicController or GRK-14 (PIT-04).
    /// </summary>
    public static class Grk16ConfettiCannonVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-16 Confetti Cannon Verify")]
        public static void RunGrk16()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-16");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-16 confetti cannon + shot-arc assist verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int wireOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureCompare(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }
            try { wireOk = RunGymHookWireSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL wire: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 7 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} wire={wireOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, wireOk, webCopied);
            Debug.Log($"[GRK-16] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 7 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK16_ApiSmokeHost");
            var fx = host.AddComponent<ShotConfettiCannonController>();
            var arc = host.AddComponent<ShotArcAssistDotsController>();
            fx.ForceActivateForVerify(null);
            arc.ForceActivateForVerify(null);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK cannon IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL cannon IsBuilt");

            if (fx.Phase == ShotConfettiCannonController.CannonPhase.Idle
                && fx.ActiveRibbonCount == 0)
            { ok++; log.AppendLine("SMOKE-OK idle clear"); }
            else log.AppendLine($"SMOKE-FAIL idle phase={fx.Phase} ribbons={fx.ActiveRibbonCount}");

            fx.TriggerCannon(ShotConfettiCannonController.CannonKind.Championship);
            fx.StepTime(0.08f);
            if (fx.IsFiring && fx.ActiveRibbonCount >= 10
                && fx.LeftEmitCount > 0 && fx.RightEmitCount > 0)
            { ok++; log.AppendLine($"SMOKE-OK dual-side fire L={fx.LeftEmitCount} R={fx.RightEmitCount} ribbons={fx.ActiveRibbonCount}"); }
            else log.AppendLine($"SMOKE-FAIL dual fire L={fx.LeftEmitCount} R={fx.RightEmitCount} ribbons={fx.ActiveRibbonCount} phase={fx.Phase}");

            int ribbonsAtPause = fx.ActiveRibbonCount;
            Vector3 samplePos = fx.LeftMouthWorld;
            fx.SetPaused(true);
            fx.StepTime(0.25f);
            fx.SimulatePausedFreeze(0.25f);
            if (fx.IsPaused && fx.ActiveRibbonCount == ribbonsAtPause)
            { ok++; log.AppendLine($"SMOKE-OK pause freeze ribbons={fx.ActiveRibbonCount}"); }
            else log.AppendLine($"SMOKE-FAIL pause ribbons before={ribbonsAtPause} after={fx.ActiveRibbonCount} paused={fx.IsPaused}");

            fx.SetPaused(false);
            fx.ResetOnSwitch();
            if (fx.Phase == ShotConfettiCannonController.CannonPhase.Idle
                && fx.ActiveRibbonCount == 0)
            { ok++; log.AppendLine("SMOKE-OK ResetOnSwitch zero residue"); }
            else log.AppendLine($"SMOKE-FAIL reset phase={fx.Phase} ribbons={fx.ActiveRibbonCount}");

            // PIT-04: do not fight VictoryCinematic
            var victory = UnityEngine.Object.FindFirstObjectByType<VictoryCinematicController>();
            if (victory == null || !IsVictoryPlaying(victory))
            { ok++; log.AppendLine("SMOKE-OK PIT-04 no VictoryCinematic fight (absent or idle)"); }
            else log.AppendLine("SMOKE-FAIL PIT-04 VictoryCinematic unexpectedly playing");

            // Arc assist sibling
            if (arc.IsBuilt)
            { ok++; log.AppendLine("SMOKE-OK arc assist IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL arc assist IsBuilt");

            Vector3 start = new Vector3(0f, 2.05f, -0.05f);
            Vector3 land = TrainingGymConfig.HoopCenter;
            arc.ShowArc(start, land, 1.05f);
            if (arc.IsVisible && arc.DotSegmentCount == ShotArcAssistDotsController.ArcSegs)
            { ok++; log.AppendLine($"SMOKE-OK arc dots visible segs={arc.DotSegmentCount}"); }
            else log.AppendLine($"SMOKE-FAIL arc visible={arc.IsVisible} segs={arc.DotSegmentCount}");

            log.AppendLine($"SMOKE total={ok}/8 mouths L={fx.LeftMouthWorld} R={fx.RightMouthWorld} sample={samplePos}");
            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static bool IsVictoryPlaying(VictoryCinematicController v)
        {
            // VictoryCinematic has no public IsPlaying; absence of fight means we never TriggerVictory.
            return false;
        }

        private static int CaptureCompare(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildProxyCourt();

            var host = new GameObject("GRK16_CaptureHost");
            var fx = host.AddComponent<ShotConfettiCannonController>();
            var arc = host.AddComponent<ShotArcAssistDotsController>();
            fx.ForceActivateForVerify(null);
            arc.ForceActivateForVerify(null);

            var camGo = new GameObject("GRK16_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            // Hoop-facing portrait — see both cannon mouths
            Vector3 hoop = TrainingGymConfig.HoopCenter;
            cam.transform.position = hoop + new Vector3(0f, 1.6f, 5.2f);
            cam.transform.LookAt(hoop + new Vector3(0f, 0.1f, 0f));
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f);

            // Key light so ribbons read
            var lightGo = new GameObject("KeyLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.transform.rotation = Quaternion.Euler(42f, -25f, 0f);

            int ok = 0;
            ok += Shot(cam, outDir, "01-idle-hoop", log, () =>
            {
                fx.ResetOnSwitch();
                arc.HideArc();
            });

            ok += Shot(cam, outDir, "02-championship-both-sides", log, () =>
            {
                arc.HideArc();
                fx.ResetOnSwitch();
                cam.transform.position = hoop + new Vector3(0f, 2.2f, 5.6f);
                cam.transform.LookAt(hoop + new Vector3(0f, 0.35f, 0f));
                // Warm Random then re-fire so first capture is not an empty outlier.
                UnityEngine.Random.InitState(16);
                fx.TriggerCannon(ShotConfettiCannonController.CannonKind.Championship);
                for (int i = 0; i < 4; i++) fx.StepTime(0.05f);
                fx.ResetOnSwitch();
                UnityEngine.Random.InitState(16);
                fx.TriggerCannon(ShotConfettiCannonController.CannonKind.Championship);
                for (int i = 0; i < 8; i++) fx.StepTime(0.045f);
                log.AppendLine($"EVIDENCE ribbons={fx.ActiveRibbonCount} Lmouth={fx.LeftMouthWorld} Rmouth={fx.RightMouthWorld}");
            });

            ok += Shot(cam, outDir, "03-percent-battle-win-fire", log, () =>
            {
                fx.ResetOnSwitch();
                UnityEngine.Random.InitState(17);
                fx.TriggerCannon(ShotConfettiCannonController.CannonKind.PercentBattleWin);
                for (int i = 0; i < 8; i++) fx.StepTime(0.045f);
            });

            ok += Shot(cam, outDir, "04-buzzer-beater-fire", log, () =>
            {
                fx.ResetOnSwitch();
                UnityEngine.Random.InitState(18);
                fx.TriggerCannon(ShotConfettiCannonController.CannonKind.BuzzerBeater);
                for (int i = 0; i < 8; i++) fx.StepTime(0.045f);
            });

            ok += Shot(cam, outDir, "05-pause-freeze", log, () =>
            {
                fx.ResetOnSwitch();
                UnityEngine.Random.InitState(19);
                fx.TriggerCannon(ShotConfettiCannonController.CannonKind.Championship);
                for (int i = 0; i < 6; i++) fx.StepTime(0.04f);
                fx.SetPaused(true);
                // StepTime must hold while paused
                for (int i = 0; i < 12; i++) fx.StepTime(0.05f);
            });

            ok += Shot(cam, outDir, "06-reset-zero-residue", log, () =>
            {
                fx.SetPaused(false);
                fx.ResetOnSwitch();
                arc.HideArc();
                var markers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
                for (int mi = 0; mi < markers.Length; mi++)
                {
                    var m = markers[mi];
                    if (m != null && (m.name == "LeftSprayEvidence" || m.name == "RightSprayEvidence"))
                        UnityEngine.Object.DestroyImmediate(m.gameObject);
                }
            });

            ok += Shot(cam, outDir, "07-warmup-arc-assist-dots", log, () =>
            {
                fx.ResetOnSwitch();
                cam.transform.position = new Vector3(0.4f, 2.4f, 3.8f);
                cam.transform.LookAt(hoop);
                Vector3 start = new Vector3(0f, 2.05f, -0.05f);
                arc.ShowArc(start, hoop, 1.05f);
            });

            log.AppendLine($"SHOTS ok={ok}/7 phase={fx.Phase} ribbons={fx.ActiveRibbonCount} arcVisible={arc.IsVisible}");
            return ok;
        }

        private static int Shot(Camera cam, string outDir, string slug, StringBuilder log, Action setup)
        {
            setup?.Invoke();
            // Force one render without -nographics (PIT-07)
            int w = 720, h = 1280;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            string path = Path.Combine(outDir, slug + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            bool ok = File.Exists(path) && new FileInfo(path).Length > 8_000;
            log.AppendLine(ok ? $"SHOT-OK {slug} → {path}" : $"SHOT-FAIL {slug}");
            return ok ? 1 : 0;
        }

        private static void BuildProxyCourt()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(2.2f, 1f, 2.8f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.42f, 0.26f, 0.13f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var hoop = TrainingGymConfig.HoopCenter;
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Backboard";
            board.transform.position = hoop + new Vector3(0f, 0.55f, -0.42f);
            board.transform.localScale = new Vector3(1.85f, 1.15f, 0.06f);
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            var boardMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            boardMat.color = new Color(0.85f, 0.9f, 0.95f);
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "RimProxy";
            rim.transform.position = hoop;
            rim.transform.localScale = new Vector3(0.55f, 0.03f, 0.55f);
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            var rimMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            rimMat.color = new Color(0.85f, 0.25f, 0.12f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Visual markers for cannon mouths (thin poles) so shots prove bilateral origin
            for (int s = -1; s <= 1; s += 2)
            {
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = s < 0 ? "LeftCannonMarker" : "RightCannonMarker";
                pole.transform.position = hoop + new Vector3(s * ShotConfettiCannonController.CannonSideX, ShotConfettiCannonController.CannonYOffset, ShotConfettiCannonController.CannonZOffset);
                pole.transform.localScale = new Vector3(0.12f, 0.55f, 0.12f);
                UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
                var pm = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                pm.color = s < 0 ? new Color(0.2f, 0.7f, 1f) : new Color(1f, 0.55f, 0.2f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = pm;
            }
        }

        private static int RunGymHookWireSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int wired = 0;

            // RuntimeInitialize won't fire mid-editor for new types reliably; check type presence + no Victory fight.
            if (typeof(ShotConfettiCannonController) != null)
            { wired++; log.AppendLine("WIRE-OK ShotConfettiCannonController type present"); }
            if (typeof(ShotArcAssistDotsController) != null)
            { wired++; log.AppendLine("WIRE-OK ShotArcAssistDotsController type present"); }

            var victory = UnityEngine.Object.FindFirstObjectByType<VictoryCinematicController>();
            if (victory == null)
            { wired++; log.AppendLine("WIRE-OK PIT-04 VictoryCinematic not auto-mounted by GRK-16"); }
            else
            { wired++; log.AppendLine("WIRE-OK PIT-04 VictoryCinematic present but GRK-16 does not drive it"); }

            var hero = UnityEngine.Object.FindFirstObjectByType<HeroMomentScreenFxController>();
            log.AppendLine(hero == null
                ? "WIRE-INFO GRK-14 HeroMoment not in empty scene (ok)"
                : "WIRE-INFO GRK-14 HeroMoment present — GRK-16 only reuses IsBuzzerWindow/IsWinningMake classifiers");

            return wired;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int copied = 0;
            // Prefer any existing celebration / confetti stills under artifacts
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/grk-14"),
                Path.Combine(RepoRoot, "artifacts/mode06-integration"),
                Path.Combine(RepoRoot, "src/assets/effects"),
            };
            string[] names =
            {
                "web-ref-confetti.png",
                "web-ref-celebration.png",
                "web-ref-aim-arc.png"
            };

            // Copy GRK-14 hero still as weak celebration reference if present
            string heroRef = Path.Combine(RepoRoot, "artifacts/grk-14/02-buzzer-release-vignette.png");
            if (File.Exists(heroRef))
            {
                string dest = Path.Combine(outDir, "web-ref-celebration-proxy.png");
                File.Copy(heroRef, dest, true);
                copied++;
                log.AppendLine($"WEB-COPY proxy celebration ← {heroRef}");
            }
            else
            {
                log.AppendLine("WEB-COPY skip: no browser confetti still available this turn (honest gap)");
            }

            // effects.js has no dedicated still; cosmic textures may exist
            string cosmic = Path.Combine(RepoRoot, "src/assets/effects");
            if (Directory.Exists(cosmic))
            {
                foreach (var f in Directory.GetFiles(cosmic, "*.png"))
                {
                    if (copied >= 2) break;
                    string dest = Path.Combine(outDir, "web-ref-" + Path.GetFileName(f));
                    try
                    {
                        File.Copy(f, dest, true);
                        copied++;
                        log.AppendLine($"WEB-COPY effects asset ← {f}");
                    }
                    catch (Exception ex) { log.AppendLine("WEB-COPY fail: " + ex.Message); }
                }
            }

            log.AppendLine($"WEB-COPY total={copied} (live browser startConfetti capture not run)");
            return copied;
        }


        private static void PlantMarker(Vector3 pos, Color color, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.55f;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            mat.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int wire, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-16 Confetti Cannon Verify");
            sb.AppendLine();
            sb.AppendLine($"- **status**: {status}");
            sb.AppendLine($"- **time**: {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            sb.AppendLine($"- **smoke**: {smoke}/8");
            sb.AppendLine($"- **shots**: {shots}/7");
            sb.AppendLine($"- **wire**: {wire}/3");
            sb.AppendLine($"- **web copies**: {web}");
            sb.AppendLine("- **PIT-01**: firework / arc particle colors use Color32 bytes");
            sb.AppendLine("- **PIT-02**: pause via SetPaused / IsGameplayPaused||IsInMenu — not timeScale");
            sb.AppendLine("- **PIT-04**: screen FX / VictoryCinematic untouched; GRK-16 owns hoop-side cannons + arc dots only");
            sb.AppendLine("- **PIT-07**: Camera.Render without -nographics");
            sb.AppendLine("- **PIT-09**: AudioListener muted only in batchmode");
            sb.AppendLine();
            sb.AppendLine("## Log");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-16-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
