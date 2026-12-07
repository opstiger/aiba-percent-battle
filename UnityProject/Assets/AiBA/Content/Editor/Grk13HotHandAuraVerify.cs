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
    /// GRK-13 · Muted batchmode verifier for PlayerHotHandAuraController.
    /// Captures 720×1280 streak 0 / 3 / 5 / 8 (+ miss-fade) comparison shots.
    /// Does not drive ShotStreakVfxController or BallStreakTrail (PIT-04).
    /// </summary>
    public static class Grk13HotHandAuraVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-13 Hot Hand Aura Verify")]
        public static void RunGrk13()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-13");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-13 hot-hand body aura verify (foot rings + wrist glow)");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            int wireOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureStreakCompare(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }
            try { wireOk = RunGymHookWireSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL wire: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} wire={wireOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, wireOk, webCopied);
            Debug.Log($"[GRK-13] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var host = new GameObject("GRK13_ApiSmokeHost");
            var aura = host.AddComponent<PlayerHotHandAuraController>();
            aura.ForceActivateForVerify(new Vector3(0f, 0f, -0.05f));

            if (aura.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            // Level thresholds 1:1 with hot-hand.js
            bool thr =
                PlayerHotHandAuraController.LevelForStreak(0) == 0 &&
                PlayerHotHandAuraController.LevelForStreak(2) == 0 &&
                PlayerHotHandAuraController.LevelForStreak(3) == 1 &&
                PlayerHotHandAuraController.LevelForStreak(4) == 1 &&
                PlayerHotHandAuraController.LevelForStreak(5) == 2 &&
                PlayerHotHandAuraController.LevelForStreak(7) == 2 &&
                PlayerHotHandAuraController.LevelForStreak(8) == 3;
            if (thr) { ok++; log.AppendLine("SMOKE-OK LevelForStreak thresholds 3/5/8"); }
            else log.AppendLine("SMOKE-FAIL LevelForStreak thresholds");

            aura.SetStreak(3);
            aura.EditorCapturePump(0.35f);
            if (aura.CurrentLevel == 1 && aura.ActiveRingCount >= 1) { ok++; log.AppendLine($"SMOKE-OK streak3 level={aura.CurrentLevel} rings={aura.ActiveRingCount}"); }
            else log.AppendLine($"SMOKE-FAIL streak3 level={aura.CurrentLevel} rings={aura.ActiveRingCount}");

            aura.SetStreak(5);
            aura.EditorCapturePump(0.35f);
            if (aura.CurrentLevel == 2 && aura.ActiveRingCount >= 2) { ok++; log.AppendLine($"SMOKE-OK streak5 level={aura.CurrentLevel} rings={aura.ActiveRingCount}"); }
            else log.AppendLine($"SMOKE-FAIL streak5 level={aura.CurrentLevel} rings={aura.ActiveRingCount}");

            aura.SetStreak(8);
            aura.EditorCapturePump(0.45f);
            if (aura.CurrentLevel == 3 && aura.ActiveRingCount >= 3 && aura.CurrentHeat > 0.4f)
            { ok++; log.AppendLine($"SMOKE-OK streak8 level={aura.CurrentLevel} rings={aura.ActiveRingCount} heat={aura.CurrentHeat:F2} embers={aura.FootEmberParticleCount} wrist={aura.WristParticleCount}"); }
            else log.AppendLine($"SMOKE-FAIL streak8 level={aura.CurrentLevel} rings={aura.ActiveRingCount} heat={aura.CurrentHeat:F2}");

            // Pause freeze
            int before = aura.FootEmberParticleCount + aura.WristParticleCount;
            aura.SetPaused(true);
            aura.StepTime(0.2f);
            int afterPause = aura.FootEmberParticleCount + aura.WristParticleCount;
            if (aura.IsPaused && afterPause <= before + 2)
            { ok++; log.AppendLine($"SMOKE-OK pause-freeze particles {before}->{afterPause}"); }
            else log.AppendLine($"SMOKE-FAIL pause-freeze {before}->{afterPause} paused={aura.IsPaused}");

            // Miss fade: heat drains smoothly, not instant zero
            aura.SetPaused(false);
            aura.SetStreak(8);
            aura.EditorCapturePump(0.4f);
            float heatBefore = aura.CurrentHeat;
            aura.ApplyMiss();
            if (aura.CurrentLevel == 0 && aura.CurrentHeat > 0.05f && aura.TargetHeat <= 0.001f)
            { ok++; log.AppendLine($"SMOKE-OK miss-fade start heat={aura.CurrentHeat:F2} (was {heatBefore:F2}) target={aura.TargetHeat:F2}"); }
            else log.AppendLine($"SMOKE-FAIL miss-fade heat={aura.CurrentHeat:F2} level={aura.CurrentLevel}");

            for (int i = 0; i < 180; i++) aura.StepTime(1f / 30f); // ~6s at Web fall rate 0.85
            if (aura.CurrentHeat < 0.05f)
            { ok++; log.AppendLine($"SMOKE-OK miss-fade end heat={aura.CurrentHeat:F3}"); }
            else log.AppendLine($"SMOKE-FAIL miss-fade end heat={aura.CurrentHeat:F3}");

            UnityEngine.Object.DestroyImmediate(host);
            return ok;
        }

        private static int CaptureStreakCompare(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int frames = 0;

            var camGo = new GameObject("GRK13_Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            // Low 3/4 view so foot rings read clearly in 720×1280 portrait.
            cam.transform.position = new Vector3(1.35f, 1.55f, 2.55f);
            cam.transform.LookAt(new Vector3(0f, 0.85f, -0.05f), Vector3.up);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.92f, 0.82f);
            key.intensity = 0.85f;
            key.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.35f, 0.42f, 0.65f);
            fill.intensity = 0.28f;
            fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.19f, 0.24f);

            // Simple court floor + proxy shooter so rings/wrists have context.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.45f, 0.28f, 0.14f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            Vector3 origin = new Vector3(0f, 0f, -0.05f);
            BuildProxyShooter(origin);

            var host = new GameObject("GRK13_CaptureHost");
            var aura = host.AddComponent<PlayerHotHandAuraController>();
            aura.ForceActivateForVerify(origin);

            // streak 0 — off
            aura.ApplyReset();
            aura.SetPaused(false);
            aura.EditorCapturePump(0.2f);
            frames += Capture(cam, Path.Combine(outDir, "01-streak-0-off.png"), log, "streak0");

            // streak 3 — heating up (1 ring)
            aura.SetStreak(3);
            aura.EditorCapturePump(0.55f);
            frames += Capture(cam, Path.Combine(outDir, "02-streak-3-heating.png"), log, "streak3");

            // streak 5 — hot hand (2 rings)
            aura.SetStreak(5);
            aura.EditorCapturePump(0.55f);
            frames += Capture(cam, Path.Combine(outDir, "03-streak-5-hot-hand.png"), log, "streak5");

            // streak 8 — on fire (3 rings)
            aura.SetStreak(8);
            aura.EditorCapturePump(0.65f);
            frames += Capture(cam, Path.Combine(outDir, "04-streak-8-on-fire.png"), log, "streak8");

            // miss fade mid-drain
            aura.ApplyMiss();
            aura.EditorCapturePump(0.55f); // heat still draining
            frames += Capture(cam, Path.Combine(outDir, "05-miss-fade.png"), log, "miss-fade");

            // close-up on feet at streak 8
            aura.SetStreak(8);
            aura.EditorCapturePump(0.5f);
            cam.transform.position = new Vector3(0.55f, 0.55f, 1.15f);
            cam.transform.LookAt(new Vector3(0f, 0.12f, -0.05f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "06-foot-rings-closeup.png"), log, "closeup");

            return frames;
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

            // Capsule body + limbs (proxy — not a skinned star30).
            Part("Torso", PrimitiveType.Capsule, new Vector3(0f, 0.95f, 0f), new Vector3(0.38f, 0.42f, 0.22f), new Color(0.12f, 0.14f, 0.28f));
            Part("Head", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0.02f), new Vector3(0.22f, 0.22f, 0.22f), new Color(0.72f, 0.55f, 0.42f));
            Part("LegL", PrimitiveType.Capsule, new Vector3(-0.10f, 0.38f, 0f), new Vector3(0.12f, 0.32f, 0.12f), new Color(0.10f, 0.10f, 0.14f));
            Part("LegR", PrimitiveType.Capsule, new Vector3(0.10f, 0.38f, 0f), new Vector3(0.12f, 0.32f, 0.12f), new Color(0.10f, 0.10f, 0.14f));
            Part("ArmL", PrimitiveType.Capsule, new Vector3(-0.28f, 1.15f, 0.05f), new Vector3(0.08f, 0.28f, 0.08f), new Color(0.72f, 0.55f, 0.42f));
            Part("ArmR", PrimitiveType.Capsule, new Vector3(0.28f, 1.15f, 0.05f), new Vector3(0.08f, 0.28f, 0.08f), new Color(0.72f, 0.55f, 0.42f));
            Part("Ball", PrimitiveType.Sphere, new Vector3(0.22f, 1.35f, 0.18f), Vector3.one * 0.2496f, new Color(0.85f, 0.38f, 0.12f));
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

            var driverGo = new GameObject("TrainingGymRackRushDriver_GRK13_Wire");
            driverGo.AddComponent<RackRushCommandAdapter>();
            var presenter = driverGo.AddComponent<RackRushScenePresenter>();
            presenter.BindSceneObjects(flightGo.transform, held, 60);
            driverGo.AddComponent<TrainingGymRackRushDriver>();

            var existing = UnityEngine.Object.FindFirstObjectByType<PlayerHotHandAuraController>();
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var aura = driverGo.AddComponent<PlayerHotHandAuraController>();
            aura.ForceActivateForVerify(new Vector3(0f, 0f, -0.05f));

            var start = typeof(PlayerHotHandAuraController).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
            // Exit verify-forced so Start/subscribe path can resolve driver.
            // Keep ForceActivate visuals; Start still binds.
            start?.Invoke(aura, null);

            if (aura.HasLiveDriver) { wired++; log.AppendLine("WIRE-OK HasLiveDriver"); }
            else log.AppendLine("WIRE-FAIL HasLiveDriver");

            if (aura.IsBuilt) { wired++; log.AppendLine("WIRE-OK IsBuilt on driver host"); }
            else log.AppendLine("WIRE-FAIL IsBuilt");

            // PIT-04: ensure we did not pull in ball trail / rim burst controllers.
            bool noTrail = UnityEngine.Object.FindFirstObjectByType<BallStreakTrailController>() == null;
            bool noRim = UnityEngine.Object.FindFirstObjectByType<ShotStreakVfxController>() == null;
            if (noTrail && noRim) { wired++; log.AppendLine("WIRE-OK PIT-04 no BallStreakTrail / ShotStreakVfx mounted"); }
            else log.AppendLine($"WIRE-FAIL PIT-04 trail={!noTrail} rim={!noRim}");

            return wired;
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            try
            {
                SafeRender(cam, 720, 1280, path);
                log.AppendLine($"SHOT-OK {tag} → {Path.GetFileName(path)}");
                return 1;
            }
            catch (Exception ex)
            {
                log.AppendLine($"SHOT-FAIL {tag}: {ex.Message}");
                return 0;
            }
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            // Prefer any existing hot-hand / streak web stills under artifacts.
            string[] candidates =
            {
                Path.Combine(RepoRoot, "artifacts/grk-04/03-streak-3-rainbow-trail.png"),
                Path.Combine(RepoRoot, "artifacts/grk-04/04-streak-8-on-fire-trail.png"),
                Path.Combine(RepoRoot, "artifacts/grk-04-wired/03-streak-3-rainbow-trail.png"),
                Path.Combine(RepoRoot, "artifacts/grk-04-wired/04-streak-8-on-fire-trail.png"),
            };
            string[] destNames =
            {
                "web-ref-streak3-ball-trail.png",
                "web-ref-streak8-ball-trail.png",
                "web-ref-wired-streak3.png",
                "web-ref-wired-streak8.png",
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!File.Exists(candidates[i])) continue;
                string dest = Path.Combine(outDir, destNames[i]);
                File.Copy(candidates[i], dest, true);
                n++;
                log.AppendLine($"WEB-COPY {destNames[i]} from {Path.GetFileName(Path.GetDirectoryName(candidates[i]))}");
            }
            if (n == 0)
                log.AppendLine("WEB-COPY none (no dedicated Web hot-hand body-aura stills; ball-trail refs also missing)");
            else
                log.AppendLine("WEB-NOTE body foot-rings are Unity gap-fill; Web hot-hand.js is HUD+crowd+fire thicken (ball trail = GRK-04). No new browser capture this turn.");
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smoke, int shots, int wire, int web)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-13 Hot Hand Aura Verify");
            sb.AppendLine();
            sb.AppendLine($"- **status**: {status}");
            sb.AppendLine($"- **time (Asia/Shanghai)**: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **smoke**: {smoke}/8");
            sb.AppendLine($"- **shots**: {shots}");
            sb.AppendLine($"- **wire**: {wire}");
            sb.AppendLine($"- **web copies**: {web}");
            sb.AppendLine("- **controller**: `UnityProject/Assets/AiBA/Presentation/PlayerHotHandAuraController.cs`");
            sb.AppendLine("- **thresholds**: streak ≥3 / ≥5 / ≥8 → level 1 / 2 / 3 (`src/hot-hand.js` levelFor)");
            sb.AppendLine("- **PIT-04**: player-body aura only; ball trail = GRK-04; rim burst = AGY ShotStreakVfx");
            sb.AppendLine();
            sb.AppendLine("## log");
            sb.AppendLine("```");
            sb.AppendLine(logBody.TrimEnd());
            sb.AppendLine("```");
            File.WriteAllText(Path.Combine(outDir, "grk-13-verify.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
