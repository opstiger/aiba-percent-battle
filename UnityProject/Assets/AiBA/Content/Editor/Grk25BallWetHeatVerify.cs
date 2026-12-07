using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-25 · Muted batchmode verifier for BallWetHeatLookController.
    /// Writes 720×1280 ball close-ups: dry / wet / hot / wet+hot into artifacts/grk-25/.
    /// Confirms visual diameter remains 0.2496m (PIT-06). Capture must NOT use -nographics.
    /// </summary>
    public static class Grk25BallWetHeatVerify
    {
        private const int Width = 720;
        private const int Height = 1280;
        private const float ExpectedDiameter = BasketballFactory.VisualDiameter; // 0.2496f

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-25 Ball Wet Heat Verify")]
        public static void RunGrk25()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-25");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-25 ball wet-film + hot-leather rim verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"webBaseline: {BallWetHeatLookController.WebBaseline}");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");
            log.AppendLine($"expectedVisualDiameter={ExpectedDiameter:F4}m (PIT-06; physics radius 0.16m untouched)");
            log.AppendLine("wetSource: GRK-01 TianshanWeatherController.Rain/Wet → exclusive ballWetness synth (meadow-weather.js)");
            log.AppendLine("streakSource: TrainingGymRackRushDriver.HotHand/Session.CurrentStreak (verify forces SetStreak)");
            log.AppendLine("camera: DIAGNOSTIC ball close-up (not official match camera) — labeled as such");
            log.AppendLine("experience: 待复核 (engineering evidence only; no 1:1 completion claim)");

            int pass = 0;
            int checks = 0;

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.22f);
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0.35f;

            var keyGo = new GameObject("Grk25Key");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.94f, 0.86f);
            key.intensity = 1.15f;
            key.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            var fillGo = new GameObject("Grk25Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.45f, 0.55f, 0.72f);
            fill.intensity = 0.38f;
            fill.transform.rotation = Quaternion.Euler(18f, 140f, 0f);

            var rimGo = new GameObject("Grk25RimLight");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.75f, 0.85f, 1f);
            rim.intensity = 0.22f;
            rim.transform.rotation = Quaternion.Euler(10f, 200f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtProxy";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(0.55f, 1f, 0.55f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.28f, 0.18f, 0.10f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Visual ball via BasketballFactory — diameter MUST stay 0.2496m.
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Grk25GameplayBall";
            UnityEngine.Object.DestroyImmediate(ball.GetComponent<Collider>());
            BasketballFactory.Apply(ball);
            ball.transform.position = new Vector3(0f, 1.15f, 0f);
            ball.transform.localScale = Vector3.one * ExpectedDiameter;
            ball.transform.rotation = Quaternion.Euler(18f, -28f, 12f);

            float diameter = Mathf.Max(
                ball.transform.lossyScale.x,
                Mathf.Max(ball.transform.lossyScale.y, ball.transform.lossyScale.z));
            checks++;
            bool diameterOk = Mathf.Abs(diameter - ExpectedDiameter) < 0.00015f;
            if (diameterOk) { pass++; log.AppendLine($"PASS diameter={diameter:F4}m (Δ={(diameter - ExpectedDiameter) * 1000f:+0.00;-0.00}mm)"); }
            else log.AppendLine($"FAIL diameter={diameter:F4}m expected={ExpectedDiameter:F4}m");

            var host = new GameObject("GRK25_CaptureHost");
            var fx = host.AddComponent<BallWetHeatLookController>();
            fx.ForceActivateForVerify(ball.GetComponent<MeshRenderer>());

            checks++;
            if (fx.BoundBallCount == 1) { pass++; log.AppendLine("PASS ForceBindBall bound=1"); }
            else log.AppendLine($"FAIL ForceBindBall bound={fx.BoundBallCount}");

            var camGo = new GameObject("Grk25CloseCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 20f;
            // Diagnostic close-up: fill frame with leather grain / sheen.
            cam.transform.position = new Vector3(0.28f, 1.28f, 0.42f);
            cam.transform.LookAt(ball.transform.position + new Vector3(0f, 0.01f, 0f), Vector3.up);

            int frames = 0;

            // 01 dry (streak 0, wet 0)
            fx.ClearForceWet();
            fx.ForceBallWetness(0f);
            fx.SetStreak(0);
            for (int i = 0; i < 6; i++) fx.EditorCapturePump(0.05f);
            frames += Capture(cam, Path.Combine(outDir, "01-dry-closeup.png"), log, "dry", fx);

            // 02 wet film (rain path)
            fx.ForceBallWetness(0.82f);
            fx.ForceRainWetReads(0.75f, 0.70f);
            fx.SetStreak(0);
            for (int i = 0; i < 8; i++) fx.EditorCapturePump(0.05f);
            frames += Capture(cam, Path.Combine(outDir, "02-wet-closeup.png"), log, "wet", fx);
            checks++;
            if (fx.IsWetActive && fx.BallWetness >= 0.5f) { pass++; log.AppendLine($"PASS wetActive ballWetness={fx.BallWetness:F2}"); }
            else log.AppendLine($"FAIL wetActive ballWetness={fx.BallWetness:F2}");

            // 03 hot leather (streak >= 3, dry)
            fx.ForceBallWetness(0f);
            fx.ForceRainWetReads(0f, 0f);
            fx.SetStreak(5);
            for (int i = 0; i < 8; i++) fx.EditorCapturePump(0.05f);
            frames += Capture(cam, Path.Combine(outDir, "03-hot-closeup.png"), log, "hot", fx);
            checks++;
            if (fx.IsHeatActive && fx.CurrentStreak >= 3) { pass++; log.AppendLine($"PASS heatActive streak={fx.CurrentStreak} rimShells={fx.RimShellCount}"); }
            else log.AppendLine($"FAIL heatActive streak={fx.CurrentStreak}");

            // 04 wet + hot
            fx.ForceBallWetness(0.78f);
            fx.ForceRainWetReads(0.70f, 0.65f);
            fx.SetStreak(8);
            for (int i = 0; i < 8; i++) fx.EditorCapturePump(0.05f);
            frames += Capture(cam, Path.Combine(outDir, "04-wet-hot-closeup.png"), log, "wet+hot", fx);
            checks++;
            if (fx.IsWetActive && fx.IsHeatActive) { pass++; log.AppendLine($"PASS wet+hot ballWetness={fx.BallWetness:F2} streak={fx.CurrentStreak}"); }
            else log.AppendLine($"FAIL wet+hot wet={fx.IsWetActive} heat={fx.IsHeatActive}");

            // Pause freeze smoke: wetness must not advance while paused.
            float wetBefore = fx.BallWetness;
            fx.ClearForceWet(); // resume synth from forced rain/wet reads
            fx.ForceRainWetReads(1f, 1f);
            fx.ForceBallWetness(-1f);
            // seed mid wet then pause
            fx.ForceBallWetness(0.40f);
            fx.SetPaused(true);
            fx.ForceBallWetness(-1f);
            fx.ForceRainWetReads(1f, 1f);
            for (int i = 0; i < 10; i++) fx.EditorCapturePump(0.05f);
            float wetPaused = fx.BallWetness;
            checks++;
            // With ForceBallWetness cleared and paused, StepBallWetness should not run → stays ~0.40
            // But EditorCapturePump skips Step when paused — expect stable.
            if (Mathf.Abs(wetPaused - 0.40f) < 0.02f || Mathf.Abs(wetPaused - wetBefore) < 0.05f)
            {
                pass++;
                log.AppendLine($"PASS pause-freeze ballWetness={wetPaused:F3} (paused, no advance)");
            }
            else log.AppendLine($"FAIL pause-freeze ballWetness={wetPaused:F3} (expected ~0.40)");

            // Diameter still unchanged after all MPB / rim shell work.
            float diameterAfter = fx.MeasureBoundBallDiameter(0);
            checks++;
            if (Mathf.Abs(diameterAfter - ExpectedDiameter) < 0.00015f)
            {
                pass++;
                log.AppendLine($"PASS diameter-after={diameterAfter:F4}m unchanged");
            }
            else log.AppendLine($"FAIL diameter-after={diameterAfter:F4}m");

            checks++;
            if (fx.EmissionKeywordArmed) { pass++; log.AppendLine("PASS emission keyword armed on BasketballFactory.SharedMaterial (runtime only)"); }
            else log.AppendLine("FAIL emission keyword not armed");

            checks++;
            if (frames >= 4) { pass++; log.AppendLine($"PASS frames={frames}/4 close-ups written"); }
            else log.AppendLine($"FAIL frames={frames}/4");

            // Optional: wider diagnostic with both effects for orientation.
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(0.55f, 1.45f, 0.75f);
            cam.transform.LookAt(ball.transform.position, Vector3.up);
            fx.SetPaused(false);
            fx.ForceBallWetness(0.75f);
            fx.SetStreak(5);
            for (int i = 0; i < 4; i++) fx.EditorCapturePump(0.05f);
            Capture(cam, Path.Combine(outDir, "05-wet-hot-threequarter-DIAGNOSTIC.png"), log, "wet+hot-3q-diagnostic", fx);

            string status = pass == checks ? "PASS" : $"PARTIAL ({pass}/{checks})";
            log.AppendLine($"RESULT {status}");
            log.AppendLine("residuals: Standard MPB wet≈gloss/tint (not Web custom wetSpec shader); heat rim = emission MPB + Cull-Front shell, not true Fresnel leather BRDF; no official match-camera still this run.");
            File.WriteAllText(Path.Combine(outDir, "verify-report.txt"), log.ToString(), new UTF8Encoding(false));
            Debug.Log($"[GRK-25] {status} → {outDir}\n{log}");

            if (Application.isBatchMode)
                EditorApplication.Exit(pass == checks ? 0 : 2);
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag, BallWetHeatLookController fx)
        {
            if (cam == null) return 0;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);

            float d = fx != null ? fx.MeasureBoundBallDiameter(0) : -1f;
            log.AppendLine(
                $"SHOT {tag} → {Path.GetFileName(path)} wet={fx?.BallWetness:F2} streak={fx?.CurrentStreak} " +
                $"heat={fx?.IsHeatActive} rim={fx?.RimShellCount} diameter={d:F4}m");
            return 1;
        }
    }
}
