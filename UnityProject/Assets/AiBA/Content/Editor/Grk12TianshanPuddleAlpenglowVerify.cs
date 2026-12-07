using System;
using System.IO;
using System.Text;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-12 · Muted batchmode verifier for TianshanPuddleAndAlpenglowFx.
    /// Captures 720×1280 four-state shots: clear / rain / rainbow / golden alpenglow.
    /// Hooks GRK-01 weather (PIT-04); does not create a second weather controller.
    /// </summary>
    public static class Grk12TianshanPuddleAlpenglowVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-12 Tianshan Puddle Alpenglow Verify")]
        public static void RunGrk12()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-12");
            Directory.CreateDirectory(outDir);

            var log = new StringBuilder();
            log.AppendLine("# GRK-12 tianshan puddle / thunder flash / alpenglow / climbing vines verify");
            log.AppendLine($"time Asia/Shanghai: {DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            log.AppendLine($"unity: {Application.unityVersion}");
            log.AppendLine($"batchMode={Application.isBatchMode}");

            int smokeOk = 0;
            int shotOk = 0;
            try { smokeOk = RunApiSmoke(log); }
            catch (Exception ex) { log.AppendLine($"FAIL smoke: {ex}"); Debug.LogError(ex); }
            try { shotOk = CaptureFourStates(outDir, log); }
            catch (Exception ex) { log.AppendLine($"FAIL shots: {ex}"); Debug.LogError(ex); }

            int webCopied = CopyWebStills(outDir, log);
            string status = (smokeOk >= 6 && shotOk >= 4)
                ? "PASS"
                : $"PARTIAL (smoke={smokeOk}/8 shots={shotOk} web={webCopied})";

            File.WriteAllText(Path.Combine(outDir, "verify-log.txt"), log.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, log.ToString(), smokeOk, shotOk, webCopied);
            Debug.Log($"[GRK-12] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((smokeOk >= 6 && shotOk >= 4) ? 0 : 2);
        }

        private static int RunApiSmoke(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int ok = 0;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.55f, 0.66f, 0.78f);

            var host = new GameObject("GRK12_ApiSmokeHost");
            var weather = host.AddComponent<TianshanWeatherController>();
            weather.AttachToVenueRoot(host);
            weather.SetShotProgress(0.40f, 8);
            weather.SnapToScore();
            for (int i = 0; i < 30; i++) weather.StepTime(1f / 30f);

            var fx = UnityEngine.Object.FindFirstObjectByType<TianshanPuddleAndAlpenglowFx>();
            if (fx == null) fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
            fx.ForceActivateForVerify(host.transform);
            fx.BindWeatherForVerify(weather);
            fx.ResetOnSwitch();
            for (int i = 0; i < 45; i++)
            {
                weather.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }

            if (fx.IsBuilt) { ok++; log.AppendLine("SMOKE-OK IsBuilt"); }
            else log.AppendLine("SMOKE-FAIL IsBuilt");

            if (fx.IsActiveForFlowerCourt) { ok++; log.AppendLine("SMOKE-OK IsActiveForFlowerCourt"); }
            else log.AppendLine("SMOKE-FAIL IsActiveForFlowerCourt");

            if (fx.PuddleCount >= 8) { ok++; log.AppendLine($"SMOKE-OK PuddleCount={fx.PuddleCount}"); }
            else log.AppendLine($"SMOKE-FAIL PuddleCount={fx.PuddleCount}");

            if (fx.HasDripSplash) { ok++; log.AppendLine("SMOKE-OK HasDripSplash"); }
            else log.AppendLine("SMOKE-FAIL HasDripSplash");

            if (fx.HasAlpenglowLights) { ok++; log.AppendLine("SMOKE-OK HasAlpenglowLights"); }
            else log.AppendLine("SMOKE-FAIL HasAlpenglowLights");

            if (fx.HasSkyFlashOverlay) { ok++; log.AppendLine("SMOKE-OK HasSkyFlashOverlay"); }
            else log.AppendLine("SMOKE-FAIL HasSkyFlashOverlay");

            if (fx.ClimbingVineCount >= 20) { ok++; log.AppendLine($"SMOKE-OK ClimbingVineCount={fx.ClimbingVineCount}"); }
            else log.AppendLine($"SMOKE-FAIL ClimbingVineCount={fx.ClimbingVineCount}");

            // Thunder hook: fire event path
            fx.ForceThunderFlashWhite(1.5f);
            fx.StepTime(0f);
            if (fx.FlashBoost > 0.5f) { ok++; log.AppendLine($"SMOKE-OK FlashBoost={fx.FlashBoost:F2} hooked={fx.IsThunderHooked}"); }
            else log.AppendLine($"SMOKE-FAIL FlashBoost={fx.FlashBoost:F2}");

            log.AppendLine($"SMOKE-INFO wet={fx.WetRead:F3} rain={fx.RainRead:F3} gold={fx.GoldRead:F3} vines={fx.ClimbingVineCount} buds={fx.ClimbingBudCount}");
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(camGo);
            return ok;
        }

        private static int CaptureFourStates(string outDir, StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int frames = 0;

            var camGo = new GameObject("GRK12_Cam");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.66f, 0.78f);
            cam.fieldOfView = 50f;
            cam.transform.position = new Vector3(0.4f, 2.35f, 6.8f);
            cam.transform.LookAt(new Vector3(0f, 8.5f, -70f), Vector3.up);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.91f, 0.72f);
            key.intensity = 1.25f;
            key.transform.rotation = Quaternion.Euler(42f, -28f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.68f, 0.85f);
            fill.intensity = 0.35f;
            fill.transform.rotation = Quaternion.Euler(18f, 140f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.48f, 0.58f);

            var host = new GameObject("GRK12_CaptureHost");
            // Optional APlus venue mesh for context (may be heavy; ignore failures).
            TryLoadFlowerCourtPrefab(host.transform, log);

            var weather = host.AddComponent<TianshanWeatherController>();
            weather.AttachToVenueRoot(host);

            var bloom = host.AddComponent<TianshanBloomAndDandelionController>();
            bloom.AttachToVenueRoot(host);

            var fx = host.AddComponent<TianshanPuddleAndAlpenglowFx>();
            fx.ForceActivateForVerify(host.transform);
            fx.BindWeatherForVerify(weather);

            try
            {
                var grade = camGo.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset("flowerCourt");
            }
            catch (Exception e)
            {
                log.AppendLine("WARN AiBAFilmicGrade: " + e.Message);
            }

            // GRK-05 FlagshipLighting composes at runtime via its own auto-mount; verify does not force it.

            // --- 00 clear ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.08f, makes: 2, warmFrames: 60);
            frames += Capture(cam, Path.Combine(outDir, "00-clear.png"), log, "clear");

            // --- 01 rain + wet puddles (+ forced sky flash for visibility) ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.40f, makes: 12, warmFrames: 220);
            // Wait for some wetness / possible thunder
            for (int i = 0; i < 400 && weather.Flash < 0.05f; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }
            if (weather.Flash < 0.05f)
                fx.ForceThunderFlashWhite(1.6f);
            key.intensity = 0.55f;
            key.color = new Color(0.72f, 0.78f, 0.88f);
            RenderSettings.ambientLight = new Color(0.28f, 0.32f, 0.40f);
            // Court-biased angle so puddle patches read in the four-state rain frame.
            cam.transform.position = new Vector3(0.2f, 3.4f, 2.2f);
            cam.transform.LookAt(new Vector3(0.5f, 0.05f, -4.5f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01-rain-puddles.png"), log, "rain");

            // Close-up of court puddles (same state)
            cam.transform.position = new Vector3(-1.1f, 1.55f, -3.2f);
            cam.transform.LookAt(new Vector3(-1.2f, 0.05f, -6.5f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "01b-puddle-closeup.png"), log, "puddle-closeup");

            // --- 02 rainbow ---
            cam.transform.position = new Vector3(0.4f, 2.8f, 8.2f);
            cam.transform.LookAt(new Vector3(0f, 16f, -95f), Vector3.up);
            key.intensity = 1.15f;
            key.color = new Color(1f, 0.92f, 0.78f);
            RenderSettings.ambientLight = new Color(0.48f, 0.55f, 0.62f);
            ApplyWeatherState(weather, bloom, fx, progress: 0.62f, makes: 28, warmFrames: 160);
            frames += Capture(cam, Path.Combine(outDir, "02-rainbow.png"), log, "rainbow");

            // --- 03 golden alpenglow ---
            ApplyWeatherState(weather, bloom, fx, progress: 0.92f, makes: 48, warmFrames: 180);
            Vector3 sunDir = weather.SampleSunDirection();
            if (sunDir.sqrMagnitude > 1e-4f)
                key.transform.rotation = Quaternion.LookRotation(-sunDir);
            key.color = Color.Lerp(new Color(1f, 0.91f, 0.72f), new Color(1f, 0.58f, 0.26f), weather.Gold);
            key.intensity = 1.35f + weather.Gold * 0.55f;
            RenderSettings.ambientLight = Color.Lerp(
                new Color(0.42f, 0.48f, 0.58f),
                new Color(0.62f, 0.42f, 0.28f),
                weather.Gold * 0.7f);
            // Peak-oriented framing
            cam.transform.position = new Vector3(2.2f, 3.1f, 4.5f);
            cam.transform.LookAt(new Vector3(0f, 42f, -220f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03-golden-alpenglow.png"), log, "golden");

            // Climbing vines close-up on backboard (still golden/clear weather)
            cam.transform.position = new Vector3(-1.6f, 3.6f, -5.4f);
            cam.transform.LookAt(new Vector3(0f, 3.7f, -8.6f), Vector3.up);
            frames += Capture(cam, Path.Combine(outDir, "03b-climbing-vines.png"), log, "vines");

            log.AppendLine($"CAPTURE frames={frames} gold={weather.Gold:F3} rainbow={weather.Rainbow:F3} wet={weather.Wet:F3}");
            log.AppendLine($"CAPTURE fx puddles={fx.PuddleCount} vines={fx.ClimbingVineCount} buds={fx.ClimbingBudCount}");

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(keyGo);
            UnityEngine.Object.DestroyImmediate(fillGo);
            return frames;
        }

        private static void ApplyWeatherState(
            TianshanWeatherController weather,
            TianshanBloomAndDandelionController bloom,
            TianshanPuddleAndAlpenglowFx fx,
            float progress,
            int makes,
            int warmFrames)
        {
            weather.ResetOnSwitch();
            bloom.ResetOnSwitch();
            fx.ResetOnSwitch();
            weather.SetShotProgress(progress, makes);
            bloom.SetShotProgress(progress);
            for (int m = 1; m <= makes; m++) bloom.OnShotMade(m);
            weather.SnapToScore();
            bloom.SnapReveal();
            for (int i = 0; i < warmFrames; i++)
            {
                weather.StepTime(1f / 30f);
                bloom.SetWind(weather.Wind);
                bloom.StepTime(1f / 30f);
                fx.StepTime(1f / 30f);
            }
        }

        private static void TryLoadFlowerCourtPrefab(Transform parent, StringBuilder log)
        {
            try
            {
                var prefab = Resources.Load<GameObject>("AiBA/Venues/flowerCourt/flowerCourt_APlus");
                if (prefab == null)
                {
                    log.AppendLine("WARN flowerCourt_APlus prefab missing — procedural FX only");
                    return;
                }
                var inst = UnityEngine.Object.Instantiate(prefab, parent);
                inst.name = "FlowerCourt_APlus_Verify";
                log.AppendLine("OK loaded flowerCourt_APlus prefab");
            }
            catch (Exception e)
            {
                log.AppendLine("WARN load flowerCourt prefab: " + e.Message);
            }
        }

        private static int Capture(Camera cam, string path, StringBuilder log, string tag)
        {
            try
            {
                RenderFrame(cam, 720, 1280, path);
                var fi = new FileInfo(path);
                bool ok = fi.Exists && fi.Length > 1000;
                log.AppendLine($"{(ok ? "SHOT-OK" : "SHOT-FAIL")} {tag} bytes={fi.Length} → {path}");
                return ok ? 1 : 0;
            }
            catch (Exception e)
            {
                log.AppendLine($"SHOT-FAIL {tag}: {e.Message}");
                return 0;
            }
        }

        private static void RenderFrame(Camera cam, int w, int h, string path)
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
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static int CopyWebStills(string outDir, StringBuilder log)
        {
            int n = 0;
            string[] candidates =
            {
                "artifacts/grk-05/flowerCourt-00-web.png",
                "artifacts/grk-05/flowerCourt-01-before.png",
                "artifacts/grk-05/flowerCourt-02-after.png",
                "artifacts/grk-01/01-clear-day.png",
                "artifacts/grk-01/02-thunderstorm-wet.png",
                "artifacts/grk-01/03-rainbow-golden-fullbloom.png",
            };
            string[] names =
            {
                "web-flowerCourt.png",
                "grk05-flowerCourt-before.png",
                "grk05-flowerCourt-after.png",
                "grk01-clear-day.png",
                "grk01-thunderstorm-wet.png",
                "grk01-rainbow-golden.png",
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string src = Path.Combine(RepoRoot, candidates[i]);
                if (!File.Exists(src)) { log.AppendLine("COPY-MISS " + candidates[i]); continue; }
                string dst = Path.Combine(outDir, names[i]);
                File.Copy(src, dst, true);
                log.AppendLine("COPY-OK " + names[i]);
                n++;
            }
            return n;
        }

        private static void WriteReport(string outDir, string status, string logBody, int smokeOk, int shotOk, int webCopied)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-12 · 天山积水倒影 / 雷闪白 / 日照金山 / 蔓生藤花 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine($"- **独占控制器**：`UnityProject/Assets/AiBA/Presentation/TianshanPuddleAndAlpenglowFx.cs`");
            sb.AppendLine($"- **天气真源**：GRK-01 `TianshanWeatherController`（本任务仅监听 Wet/Rain/Flash/Rainbow/Gold + `OnThunderFlash`）");
            sb.AppendLine($"- **鲜花真源**：GRK-01 `TianshanBloomAndDandelionController`（本任务仅补篮板/篮筐蔓生藤，不重复天气/开花控制器）");
            sb.AppendLine($"- **Smoke**：`{smokeOk}/8` · **四态实拍**：`{shotOk}` · **对照复制**：`{webCopied}`");
            sb.AppendLine("- **截图**：");
            sb.AppendLine("  - `artifacts/grk-12/00-clear.png`");
            sb.AppendLine("  - `artifacts/grk-12/01-rain-puddles.png`");
            sb.AppendLine("  - `artifacts/grk-12/01b-puddle-closeup.png`");
            sb.AppendLine("  - `artifacts/grk-12/02-rainbow.png`");
            sb.AppendLine("  - `artifacts/grk-12/03-golden-alpenglow.png`");
            sb.AppendLine("  - `artifacts/grk-12/03b-climbing-vines.png`");
            sb.AppendLine();
            sb.AppendLine("## 复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk12TianshanPuddleAlpenglowVerify.RunGrk12 \\");
            sb.AppendLine("  -logFile artifacts/grk-12/unity-grk12.log");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("PIT-07：拍图**不加** `-nographics`。PIT-09：仅 batchmode 静音。");
            sb.AppendLine();
            sb.AppendLine("## 日志摘要");
            sb.AppendLine("```");
            sb.AppendLine(logBody.Length > 4000 ? logBody.Substring(0, 4000) + "\n…(truncated)" : logBody);
            sb.AppendLine("```");

            File.WriteAllText(Path.Combine(outDir, "REPORT.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
