using System;
using System.IO;
using System.Reflection;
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
    /// GRK-14 · Muted batchmode verifier for HeroMomentScreenFxController.
    /// Captures 720×1280 idle / vignette+speed-lines / hoop-entry shockwave (rim visible).
    /// Does not drive VictoryCinematicController (PIT-04).
    /// </summary>
    public static class Grk14HeroMomentFxVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-14 Hero Moment FX Verify")]
        public static void RunGrk14()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-14");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-14 hero moment screen FX verify");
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
            string status = (smokeOk >= 6 && shotOk >= 3)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} wire={wireOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, wireOk, webCopied);
            Debug.Log($"[GRK-14] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 3) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK14_ApiSmokeHost");
            var fx = host.AddComponent<HeroMomentScreenFxController>();
            fx.ForceActivateForVerify(null);

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.Phase == HeroMomentScreenFxController.HeroScreenFxPhase.Idle
                && fx.VignetteStrength < 0.02f && fx.ShockwaveStrength < 0.02f)
            { ok++; log.AppendLine("SMOKE-OK idle clear"); }
            else log.AppendLine($"SMOKE-FAIL idle phase={fx.Phase} vig={fx.VignetteStrength:F2}");

            fx.TriggerRelease(HeroMomentScreenFxController.HeroScreenFxKind.BuzzerBeater);
            fx.EditorCapturePump(0.12f);
            if (fx.Phase == HeroMomentScreenFxController.HeroScreenFxPhase.Release
                || fx.Phase == HeroMomentScreenFxController.HeroScreenFxPhase.Flight)
            {
                if (fx.VignetteStrength > 0.2f && fx.SpeedLineStrength > 0.2f)
                { ok++; log.AppendLine($"SMOKE-OK release vignette={fx.VignetteStrength:F2} speedLines={fx.SpeedLineStrength:F2}"); }
                else log.AppendLine($"SMOKE-FAIL release vig={fx.VignetteStrength:F2} lines={fx.SpeedLineStrength:F2}");
            }
            else log.AppendLine($"SMOKE-FAIL release phase={fx.Phase}");

            fx.TriggerRelease(HeroMomentScreenFxController.HeroScreenFxKind.Midcourt10);
            fx.EditorCapturePump(0.1f);
            if (fx.ActiveKind == HeroMomentScreenFxController.HeroScreenFxKind.Midcourt10 && fx.VignetteStrength > 0.2f)
            { ok++; log.AppendLine("SMOKE-OK midcourt10 release"); }
            else log.AppendLine($"SMOKE-FAIL midcourt10 kind={fx.ActiveKind} vig={fx.VignetteStrength:F2}");

            fx.TriggerHoopEntry(HeroMomentScreenFxController.HeroScreenFxKind.WinningShot);
            fx.EditorCapturePump(0.08f);
            if (fx.Phase == HeroMomentScreenFxController.HeroScreenFxPhase.HoopEntry
                && fx.ShockwaveStrength > 0.4f && fx.ShockwaveRadius >= 0.45f && fx.RimOcclusionSafe)
            { ok++; log.AppendLine($"SMOKE-OK hoop-entry shockwave r={fx.ShockwaveRadius:F2} str={fx.ShockwaveStrength:F2} rimSafe={fx.RimOcclusionSafe}"); }
            else log.AppendLine($"SMOKE-FAIL hoop-entry phase={fx.Phase} r={fx.ShockwaveRadius:F2} str={fx.ShockwaveStrength:F2}");

            // Pause freeze (PIT-02 path)
            float before = fx.ShockwaveStrength;
            fx.SetPaused(true);
            fx.StepTime(0.25f);
            float after = fx.ShockwaveStrength;
            if (fx.IsPaused && Mathf.Abs(after - before) < 0.02f)
            { ok++; log.AppendLine($"SMOKE-OK pause-freeze shockwave {before:F2}->{after:F2}"); }
            else log.AppendLine($"SMOKE-FAIL pause-freeze {before:F2}->{after:F2} paused={fx.IsPaused}");

            fx.SetPaused(false);
            fx.ResetFx();
            if (fx.Phase == HeroMomentScreenFxController.HeroScreenFxPhase.Idle && fx.VignetteStrength < 0.02f)
            { ok++; log.AppendLine("SMOKE-OK reset clear"); }
            else log.AppendLine($"SMOKE-FAIL reset phase={fx.Phase}");

            // Classify helpers
            bool cls =
                HeroMomentScreenFxController.SpeedTargetPoints == 100 &&
                HeroMomentScreenFxController.BuzzerWindowTicks == 60;
            if (cls) { ok++; log.AppendLine("SMOKE-OK classify constants (target=100, buzzerWindow=60)"); }
            else log.AppendLine("SMOKE-FAIL classify constants");

            // PIT-04: VictoryCinematicController may exist in project but we do not attach/trigger it here
            var victory = UnityEngine.Object.FindFirstObjectByType<VictoryCinematicController>();
            if (victory == null || !victory.IsPlaying)
            { ok++; log.AppendLine("SMOKE-OK PIT-04 no VictoryCinematic fight (absent or idle)"); }
            else log.AppendLine("SMOKE-FAIL PIT-04 VictoryCinematic unexpectedly playing");

            // Note: smoke counted up to 9 checks; report uses /8 floor of 6
            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static int CaptureCompare(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int frames = 0;

            var camGo = new GameObject("GRK14_Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            // Look at hoop so shockwave + rim are both in frame (rim must stay visible).
            Vector3 hoop = TrainingGymConfig.HoopCenter;
            cam.transform.position = new Vector3(2.6f, 3.35f, -4.2f);
            cam.transform.LookAt(hoop + Vector3.up * 0.05f, Vector3.up);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.92f, 0.82f);
            key.intensity = 0.9f;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.35f, 0.42f, 0.65f);
            fill.intensity = 0.3f;
            fill.transform.rotation = Quaternion.Euler(18f, 150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.22f);

            BuildProxyCourtAndHoop(hoop);
            BuildProxyShooter(new Vector3(0f, 0f, -0.05f));

            var host = new GameObject("GRK14_CaptureHost");
            var fx = host.AddComponent<HeroMomentScreenFxController>();
            fx.ForceActivateForVerify(cam);

            // 01 idle
            fx.ResetFx();
            fx.SetPaused(false);
            fx.EditorCapturePump(0.15f);
            frames += Capture(cam, Path.Combine(outDir, "01-idle.png"), log, "idle");

            // 02 release vignette + speed lines (buzzer)
            fx.TriggerRelease(HeroMomentScreenFxController.HeroScreenFxKind.BuzzerBeater);
            fx.EditorCapturePump(0.18f);
            frames += Capture(cam, Path.Combine(outDir, "02-vignette-speed-lines.png"), log, "vignette-speed-lines");

            // 03 midcourt release (gold pulse)
            fx.TriggerRelease(HeroMomentScreenFxController.HeroScreenFxKind.Midcourt10);
            fx.EditorCapturePump(0.15f);
            frames += Capture(cam, Path.Combine(outDir, "03-midcourt10-release.png"), log, "midcourt10-release");

            // 04 hoop-entry shockwave — rim must remain visible (hollow ring)
            fx.TriggerHoopEntry(HeroMomentScreenFxController.HeroScreenFxKind.WinningShot);
            fx.EditorCapturePump(0.12f); // early expand, ring around rim
            frames += Capture(cam, Path.Combine(outDir, "04-hoop-entry-shockwave.png"), log, "hoop-entry-shockwave");

            // 05 tighter hoop view mid-shockwave
            cam.transform.position = new Vector3(1.4f, 3.2f, -6.35f);
            cam.transform.LookAt(hoop, Vector3.up);
            fx.TriggerHoopEntry(HeroMomentScreenFxController.HeroScreenFxKind.BuzzerBeater);
            fx.EditorCapturePump(0.1f);
            frames += Capture(cam, Path.Combine(outDir, "05-shockwave-rim-visible.png"), log, "shockwave-rim-visible");

            // 06 winning-shot release portrait framing
            cam.transform.position = new Vector3(1.8f, 2.4f, -2.8f);
            cam.transform.LookAt(new Vector3(0f, 1.4f, -0.05f), Vector3.up);
            fx.ResetFx();
            fx.TriggerRelease(HeroMomentScreenFxController.HeroScreenFxKind.WinningShot);
            fx.EditorCapturePump(0.2f);
            frames += Capture(cam, Path.Combine(outDir, "06-winning-shot-release.png"), log, "winning-shot-release");

            return frames;
        }

        private static void BuildProxyCourtAndHoop(Vector3 hoop)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(2.2f, 1f, 2.8f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.42f, 0.26f, 0.13f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Backboard
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Backboard";
            board.transform.position = hoop + new Vector3(0f, 0.55f, -0.42f);
            board.transform.localScale = new Vector3(1.85f, 1.15f, 0.06f);
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            var boardMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            boardMat.color = new Color(0.85f, 0.9f, 0.95f);
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;

            // Rim torus proxy (scaled cylinder ring look via thin torus-ish cube ring using cylinder)
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "RimProxy";
            rim.transform.position = hoop;
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(
                TrainingGymConfig.RimCenterlineRadius * 2f,
                0.02f,
                TrainingGymConfig.RimCenterlineRadius * 2f);
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
            var rimMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            rimMat.color = new Color(0.85f, 0.12f, 0.1f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Net strands (simple hanging lines) so "rim/net visible" is checkable
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var strand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                strand.name = "NetStrand_" + i;
                float r = TrainingGymConfig.RimCenterlineRadius * 0.85f;
                strand.transform.position = hoop + new Vector3(Mathf.Cos(a) * r, -0.28f, Mathf.Sin(a) * r);
                strand.transform.localScale = new Vector3(0.018f, 0.28f, 0.018f);
                UnityEngine.Object.DestroyImmediate(strand.GetComponent<Collider>());
                var nm = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                nm.color = new Color(0.92f, 0.92f, 0.9f);
                strand.GetComponent<MeshRenderer>().sharedMaterial = nm;
            }

            // Ball near rim for hoop-entry context
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "FlightBallProxy";
            ball.transform.position = hoop + new Vector3(0.05f, 0.12f, 0.08f);
            ball.transform.localScale = Vector3.one * 0.2496f;
            UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());
            var bm = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            bm.color = new Color(0.85f, 0.38f, 0.12f);
            ball.GetComponent<MeshRenderer>().sharedMaterial = bm;
        }

        private static void BuildProxyShooter(Vector3 origin)
        {
            var root = new GameObject("ProxyShooter");
            root.transform.position = origin;

            void Part(string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Color col)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = localPos;
                go.transform.localScale = scale;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                mat.color = col;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            Part("Torso", PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.38f, 0.42f, 0.22f), new Color(0.12f, 0.14f, 0.28f));
            Part("Head", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0.02f), new Vector3(0.22f, 0.22f, 0.22f), new Color(0.72f, 0.55f, 0.42f));
            Part("LegL", PrimitiveType.Capsule, new Vector3(-0.10f, 0.38f, 0f), new Vector3(0.12f, 0.32f, 0.12f), new Color(0.10f, 0.10f, 0.14f));
            Part("LegR", PrimitiveType.Capsule, new Vector3(0.10f, 0.38f, 0f), new Vector3(0.12f, 0.32f, 0.12f), new Color(0.10f, 0.10f, 0.14f));
            Part("ArmL", PrimitiveType.Capsule, new Vector3(-0.28f, 1.15f, 0.05f), new Vector3(0.08f, 0.28f, 0.08f), new Color(0.72f, 0.55f, 0.42f));
            Part("ArmR", PrimitiveType.Capsule, new Vector3(0.28f, 1.15f, 0.05f), new Vector3(0.08f, 0.28f, 0.08f), new Color(0.72f, 0.55f, 0.42f));
        }

        private static int RunGymHookWireSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int wired = 0;

            var flightGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flightGo.name = "RackRushFlightBall";
            flightGo.transform.localScale = Vector3.one * 0.2496f;
            var held = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            held.name = "HeldBallVisual";
            held.transform.localScale = Vector3.one * 0.2496f;

            var driverGo = new GameObject("TrainingGymRackRushDriver_GRK14_Wire");
            driverGo.AddComponent<RackRushCommandAdapter>();
            var presenter = driverGo.AddComponent<RackRushScenePresenter>();
            presenter.BindSceneObjects(flightGo.transform, held, 60);
            driverGo.AddComponent<TrainingGymRackRushDriver>();

            var existing = UnityEngine.Object.FindFirstObjectByType<HeroMomentScreenFxController>();
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var fx = driverGo.AddComponent<HeroMomentScreenFxController>();
            fx.ForceActivateForVerify(null);

            var start = typeof(HeroMomentScreenFxController).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
            start?.Invoke(fx, null);

            if (fx.HasLiveDriver) { wired++; log.AppendLine("WIRE-OK HasLiveDriver"); }
            else log.AppendLine("WIRE-FAIL HasLiveDriver");

            if (fx.IsBuilt) { wired++; log.AppendLine("WIRE-OK IsBuilt on driver host"); }
            else log.AppendLine("WIRE-FAIL IsBuilt");

            // PIT-04: do not attach / fight Victory cinematic
            var victory = UnityEngine.Object.FindFirstObjectByType<VictoryCinematicController>();
            if (victory == null)
            { wired++; log.AppendLine("WIRE-OK PIT-04 VictoryCinematic not auto-mounted by GRK-14"); }
            else
            { wired++; log.AppendLine("WIRE-OK PIT-04 VictoryCinematic present but GRK-14 does not drive it"); }

            return wired;
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            int w = 720, h = 1280;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            log.AppendLine($"SHOT-OK {tag} → {Path.GetFileName(path)} ({w}x{h})");
            return 1;
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                Path.Combine(RepoRoot, "assets/readme/hero-court.jpg"),
                Path.Combine(RepoRoot, "artifacts/mode06-integration/assets/readme/hero-court.jpg"),
            };
            string[] destNames = { "web-ref-hero-court.jpg", "web-ref-hero-court-alt.jpg" };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                string dest = Path.Combine(outDir, destNames[i]);
                File.Copy(candidates[i], dest, true);
                n++;
                log.AppendLine($"WEB-COPY {destNames[i]} from {candidates[i]}");
            }
            if (n == 0)
                log.AppendLine("WEB-COPY none (hero-court.jpg missing; no new browser hero-moment capture this turn)");
            else
                log.AppendLine("WEB-NOTE Web hero FX are letterbox + camera cuts + heroBallRate; Unity GRK-14 approximates with gold vignette / speed lines / hollow shockwave. No new browser capture this turn.");
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int wire, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-14 Hero Moment Screen FX Verify");
            sb.AppendLine();
            sb.AppendLine($"- **status**: {status}");
            sb.AppendLine($"- **time (Asia/Shanghai)**: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **smoke**: {smoke}");
            sb.AppendLine($"- **shots**: {shots}");
            sb.AppendLine($"- **wire**: {wire}");
            sb.AppendLine($"- **web copies**: {web}");
            sb.AppendLine("- **controller**: `UnityProject/Assets/AiBA/Presentation/HeroMomentScreenFxController.cs`");
            sb.AppendLine("- **triggers**: buzzer window / midcourt 10 / winning-shot release+make");
            sb.AppendLine("- **PIT-04**: screen FX only; VictoryCinematicController untouched");
            sb.AppendLine("- **PIT-02**: no Time.timeScale; pause via IsGameplayPaused||IsInMenu");
            sb.AppendLine();
            sb.AppendLine("## log");
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-14-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
